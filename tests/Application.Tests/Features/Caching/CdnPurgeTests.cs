using System.Net;
using System.Text;
using System.Text.Json;

using Application.Common.Interfaces;

using Common.Tests.Fixtures;

using Domain.Common;
using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using FluentValidation;

using Infrastructure;
using Infrastructure.Options;
using Infrastructure.Services;
using Infrastructure.Services.Cdn;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Xunit;

using MsOptions = Microsoft.Extensions.Options.Options;

namespace Application.Tests.Features.Caching;

public sealed class CdnPurgeTests : IDisposable
{
    private const string SiteUrl = "https://www.quizlas.se";
    private const string ZoneId = "0123456789abcdef0123456789abcdef";

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly RecordingHandler _handler = new();
    private readonly CdnPurgeQueue _queue = new();
    private readonly CdnPurgeUrls _urls = new(SiteUrl + "/");
    private readonly List<IDisposable> _disposables = [];

    public void Dispose()
    {
        foreach (var disposable in _disposables)
        {
            disposable.Dispose();
        }

        _context.Dispose();
        _handler.Dispose();
    }

    // ----- URLs per event -----

    [Fact]
    public void ForQuiz_ListsTheQuizPageAndEveryListingPage()
    {
        var quizId = Guid.NewGuid();

        var urls = _urls.ForQuiz(quizId).ToList();

        urls.Should().Contain($"{SiteUrl}/quiz/{quizId}");
        urls.Should().Contain([$"{SiteUrl}/", $"{SiteUrl}/explore", $"{SiteUrl}/sitemap.xml"]);
        urls.Should().Contain(Enumerable.Range(2, 4).Select(page => $"{SiteUrl}/explore?page={page}"));
        urls.Should().Contain(SeasonCatalog.All.Select(s => $"{SiteUrl}/{s.Slug}"));
        urls.Should().OnlyHaveUniqueItems();
        urls.Should().AllSatisfy(url => url.Should().NotContain(".se//"));
    }

    [Fact]
    public void ForSeason_ListsTheSeasonAndLandingPage_AndSkipsUnknownSeasons()
    {
        _urls.ForSeason("julquiz").Should().Equal($"{SiteUrl}/julquiz", $"{SiteUrl}/");
        _urls.ForSeason("paskquiz").Should().Equal($"{SiteUrl}/");
    }

    [Fact]
    public void ForProfiles_EscapesUsernamesAndSkipsEmptyOnes()
    {
        _urls.ForProfiles(["niklas", null, " ", "å ä"])
            .Should().Equal($"{SiteUrl}/u/niklas", $"{SiteUrl}/u/%C3%A5%20%C3%A4");
    }

    // ----- Invalidator -----

    [Fact]
    public void Invalidator_QueuesWithoutBlocking_AndSkipsEmptyProfilePurges()
    {
        var invalidator = new CloudflareCdnCacheInvalidator(_queue, _urls);
        var ownerId = Guid.NewGuid();

        invalidator.PurgeProfiles(null, " ");
        invalidator.PurgeQuiz(Guid.NewGuid(), ownerId);

        _queue.Reader.TryRead(out var request).Should().BeTrue();
        request!.OwnerIds.Should().Equal(ownerId);
        request.Everything.Should().BeFalse();
        _queue.Reader.TryRead(out _).Should().BeFalse();
    }

    [Fact]
    public void NoOpInvalidator_IsUsedWhenCloudflareIsNotConfigured()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>());

        provider.GetRequiredService<ICdnCacheInvalidator>().Should().BeOfType<NoOpCdnCacheInvalidator>();
    }

    [Fact]
    public void CloudflareInvalidator_IsUsedWhenZoneAndTokenAreSet()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Cloudflare:ZoneId"] = ZoneId,
            ["Cloudflare:ApiToken"] = "token"
        });

        provider.GetRequiredService<ICdnCacheInvalidator>().Should().BeOfType<CloudflareCdnCacheInvalidator>();
    }

    [Theory]
    [InlineData(ZoneId, "", false)]
    [InlineData("", "token", false)]
    [InlineData("not-a-zone", "token", false)]
    [InlineData("", "", true)]
    [InlineData(ZoneId, "token", true)]
    public void Options_RequireBothZoneAndToken(string zoneId, string token, bool valid)
    {
        var options = new CloudflareOptions { ZoneId = zoneId, ApiToken = token };

        new CloudflareOptionsValidation().Validate(options).IsValid.Should().Be(valid);
    }

    // ----- Worker: coalescing, dedupe, chunks, purge_everything -----

    [Fact]
    public async Task Worker_MergesAndDedupesRequestsIntoOnePurge()
    {
        var invalidator = new CloudflareCdnCacheInvalidator(_queue, _urls);
        var quizId = Guid.NewGuid();
        invalidator.PurgeQuiz(quizId, ownerId: null);
        invalidator.PurgeQuiz(quizId, ownerId: null);
        invalidator.PurgeSeason("julquiz");

        using var worker = CreateWorker();
        await worker.ProcessPendingAsync(CancellationToken.None);

        _handler.Bodies.Should().ContainSingle();
        var files = Files(_handler.Bodies[0]);
        files.Should().OnlyHaveUniqueItems();
        files.Should().BeEquivalentTo(_urls.ForQuiz(quizId));
        _handler.Requests[0].Headers.Authorization!.ToString().Should().Be("Bearer token");
        _handler.Requests[0].RequestUri!.ToString().Should().EndWith($"zones/{ZoneId}/purge_cache");
    }

    [Fact]
    public async Task Worker_SendsAtMost30UrlsPerRequest()
    {
        var urls = Enumerable.Range(0, 40).Select(i => $"{SiteUrl}/quiz/{i}").ToArray();
        _queue.Enqueue(new CdnPurgeRequest(urls, [], Everything: false));

        using var worker = CreateWorker();
        await worker.ProcessPendingAsync(CancellationToken.None);

        _handler.Bodies.Select(body => Files(body).Count).Should().Equal(30, 10);
    }

    [Fact]
    public async Task Worker_PurgesEverythingInsteadOfUrls_WhenAnyRequestAsksForIt()
    {
        var invalidator = new CloudflareCdnCacheInvalidator(_queue, _urls);
        invalidator.PurgeQuiz(Guid.NewGuid(), Guid.NewGuid());
        invalidator.PurgeEverything();

        using var worker = CreateWorker();
        await worker.ProcessPendingAsync(CancellationToken.None);

        _handler.Bodies.Should().ContainSingle();
        using var json = JsonDocument.Parse(_handler.Bodies[0]);
        json.RootElement.GetProperty("purge_everything").GetBoolean().Should().BeTrue();
        json.RootElement.TryGetProperty("files", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Worker_AddsTheOwnersProfilePage()
    {
        var owner = new User
        {
            Email = "niklas@example.com",
            FirstName = "Niklas",
            LastName = "B",
            PasswordHash = "hash",
            Username = "niklas"
        };
        _context.Users.Add(owner);
        await _context.SaveChangesAsync();

        new CloudflareCdnCacheInvalidator(_queue, _urls).PurgeQuiz(Guid.NewGuid(), owner.Id);
        using var worker = CreateWorker();
        await worker.ProcessPendingAsync(CancellationToken.None);

        Files(_handler.Bodies.Single()).Should().Contain($"{SiteUrl}/u/niklas");
    }

    [Fact]
    public async Task Worker_DoesNothingWhenTheQueueIsEmpty()
    {
        using var worker = CreateWorker();
        await worker.ProcessPendingAsync(CancellationToken.None);

        _handler.Requests.Should().BeEmpty();
    }

    // ----- Failures -----

    [Fact]
    public async Task Client_ReturnsFalseOnCloudflareError_WithoutThrowing()
    {
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"success":false,"errors":[{"code":1012,"message":"Request must contain one of purge_everything, files"}]}""", Encoding.UTF8, "application/json")
        };

        var succeeded = await CreateClient().PurgeUrlsAsync([$"{SiteUrl}/"], CancellationToken.None);

        succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task Client_ReturnsFalseWhenCloudflareIsUnreachable_WithoutThrowing()
    {
        _handler.Respond = _ => throw new HttpRequestException("Connection refused");

        var succeeded = await CreateClient().PurgeEverythingAsync(CancellationToken.None);

        succeeded.Should().BeFalse();
    }

    // ----- Second, delayed purge -----

    [Fact]
    public async Task Worker_RepeatsThePurgeOnceAfterTheDelay()
    {
        var invalidator = new CloudflareCdnCacheInvalidator(_queue, _urls);
        var quizId = Guid.NewGuid();
        invalidator.PurgeQuiz(quizId, ownerId: null);
        using var worker = CreateWorker(repeatDelay: TimeSpan.FromMilliseconds(50));

        await worker.ProcessPendingAsync(CancellationToken.None);
        var repeat = await WaitForQueuedAsync();

        repeat.IsRepeat.Should().BeTrue();
        repeat.Urls.Should().BeEquivalentTo(_urls.ForQuiz(quizId));

        // Purging the repeat doesn't schedule a third purge.
        _queue.Enqueue(repeat);
        await worker.ProcessPendingAsync(CancellationToken.None);
        await Task.Delay(200);
        _queue.Reader.TryRead(out _).Should().BeFalse();
        _handler.Bodies.Should().HaveCount(2);
    }

    // ----- CacheInvalidationService decides when a quiz change is public -----

    [Theory]
    [InlineData(PublicationStatus.Draft, false, false)]
    [InlineData(PublicationStatus.Rejected, false, false)]
    [InlineData(PublicationStatus.Approved, false, true)]
    [InlineData(PublicationStatus.PendingApproval, false, true)]
    [InlineData(PublicationStatus.Draft, true, true)]
    public void InvalidateQuiz_PurgesOnlyQuizzesThatAreOrWerePublic(PublicationStatus status, bool wasPublic, bool purged)
    {
        var cdn = Substitute.For<ICdnCacheInvalidator>();
        using var cache = new MemoryCacheService();
        var ownerId = Guid.NewGuid();
        var quiz = new Quiz
        {
            Title = "Julquiz",
            Description = "",
            DecisiveQuestion = "Q",
            DecisiveAnswer = "A",
            OwnerId = ownerId,
            PublicationStatus = status
        };

        new CacheInvalidationService(cache, cdn).InvalidateQuiz(quiz, wasPublic);

        cdn.ReceivedCalls().Should().HaveCount(purged ? 1 : 0);
        if (purged)
        {
            cdn.Received(1).PurgeQuiz(quiz.Id, ownerId);
        }
    }

    [Fact]
    public void BannerAndSeasonChanges_PurgeTheRightPages()
    {
        var cdn = Substitute.For<ICdnCacheInvalidator>();
        using var cache = new MemoryCacheService();
        var service = new CacheInvalidationService(cache, cdn);

        service.InvalidateBanner();
        service.InvalidateSeason("julquiz");

        cdn.Received(1).PurgeEverything();
        cdn.Received(1).PurgeSeason("julquiz");
    }

    [Fact]
    public void UserPublicContent_PurgesTheirQuizzesAndBothProfiles()
    {
        var cdn = Substitute.For<ICdnCacheInvalidator>();
        using var cache = new MemoryCacheService();
        var quizIds = new[] { Guid.NewGuid(), Guid.NewGuid() };

        new CacheInvalidationService(cache, cdn).InvalidateUserPublicContent(quizIds, "gammalt", "nytt");

        cdn.Received(1).PurgeQuiz(quizIds[0], null);
        cdn.Received(1).PurgeQuiz(quizIds[1], null);
        cdn.Received(1).PurgeProfiles("gammalt", "nytt");
    }

    // ----- Helpers -----

    private CloudflarePurgeClient CreateClient()
    {
        var httpClient = new HttpClient(_handler, disposeHandler: false) { BaseAddress = new Uri("https://api.cloudflare.com/client/v4/") };
        _disposables.Add(httpClient);
        return new(
            httpClient,
            MsOptions.Create(new CloudflareOptions { ZoneId = ZoneId, ApiToken = "token", SiteUrl = SiteUrl }),
            NullLogger<CloudflarePurgeClient>.Instance);
    }

    private CloudflareCachePurgeWorker CreateWorker(TimeSpan? repeatDelay = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IApplicationDbContext>(_context);
        var provider = services.BuildServiceProvider();
        _disposables.Add(provider);

        return new CloudflareCachePurgeWorker(
            _queue,
            CreateClient(),
            _urls,
            provider.GetRequiredService<IServiceScopeFactory>(),
            MsOptions.Create(new CloudflareOptions { ZoneId = ZoneId, ApiToken = "token", SiteUrl = SiteUrl }),
            new CdnPurgeTimings(TimeSpan.Zero, repeatDelay ?? TimeSpan.FromHours(1)),
            TimeProvider.System,
            NullLogger<CloudflareCachePurgeWorker>.Instance);
    }

    private async Task<CdnPurgeRequest> WaitForQueuedAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _queue.Reader.WaitToReadAsync(timeout.Token).ConfigureAwait(false);
        _queue.Reader.TryRead(out var request).Should().BeTrue();
        return request!;
    }

    private static List<string> Files(string body)
    {
        using var json = JsonDocument.Parse(body);
        return [.. json.RootElement.GetProperty("files").EnumerateArray().Select(e => e.GetString()!)];
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddSingleton<IValidator<CloudflareOptions>, CloudflareOptionsValidation>();
        InfrastructureServiceRegistration.AddCdnCachePurging(services, configuration);
        return services.BuildServiceProvider();
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        public List<string> Bodies { get; } = [];

        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"success":true,"errors":[]}""", Encoding.UTF8, "application/json")
            };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            return Respond(request);
        }
    }
}
