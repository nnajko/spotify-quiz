using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Services;

internal sealed partial class CreditService(
    IApplicationDbContext context,
    ILogger<CreditService> logger
) : ICreditService
{
    public async Task<int> GetAvailableCreditsAsync(Guid userId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        return await context.Credits
            .CountAsync(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now, ct)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Credit>> GetAvailableCreditsDetailedAsync(Guid userId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        return await context.Credits
            .AsNoTracking()
            .Where(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now)
            .OrderBy(c => c.ExpiresAt) // FIFO - closest to expiration first
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<Result<Credit>> UseCreditAsync(Guid userId, Guid quizId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        // Get the oldest available credit (FIFO)
        var credit = await context.Credits
            .Where(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now)
            .OrderBy(c => c.ExpiresAt)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        if (credit is null)
        {
            LogNoCreditsAvailable(userId);
            return Result.Failure<Credit>(CreditErrors.InsufficientCredits);
        }

        // Mark credit as used
        credit.IsUsed = true;
        credit.UsedAt = now;
        credit.UsedForQuizId = quizId;

        // Get current balance for transaction logging
        var balanceAfter = await context.Credits
            .CountAsync(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now && c.Id != credit.Id, ct)
            .ConfigureAwait(false);

        // Log the transaction
        var transaction = new CreditTransaction
        {
            UserId = userId,
            CreditId = credit.Id,
            Type = CreditTransactionType.Use,
            Amount = -1,
            BalanceAfter = balanceAfter,
            Timestamp = now,
            Description = "Used credit for quiz generation",
            QuizId = quizId
        };

        context.CreditTransactions.Add(transaction);
        await context.SaveChangesAsync(ct).ConfigureAwait(false);

        LogCreditUsed(userId, credit.Id, quizId, balanceAfter);

        return credit;
    }

    public async Task<Result> RefundCreditAsync(Guid userId, Guid quizId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        // Find the credit that was used for this quiz
        var credit = await context.Credits
            .FirstOrDefaultAsync(c => c.UserId == userId && c.UsedForQuizId == quizId, ct)
            .ConfigureAwait(false);

        if (credit is null)
        {
            LogRefundCreditNotFound(quizId, userId);
            return Result.Failure(CreditErrors.RefundFailed);
        }

        // Restore the credit
        credit.IsUsed = false;
        credit.UsedAt = null;
        credit.UsedForQuizId = null;

        // Get current balance for transaction logging (including the restored credit)
        var balanceAfter = await context.Credits
            .CountAsync(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now, ct)
            .ConfigureAwait(false) + 1; // +1 for the credit we're restoring

        // Log the transaction
        var transaction = new CreditTransaction
        {
            UserId = userId,
            CreditId = credit.Id,
            Type = CreditTransactionType.Refund,
            Amount = 1,
            BalanceAfter = balanceAfter,
            Timestamp = now,
            Description = "Refunded credit due to failed quiz generation",
            QuizId = quizId
        };

        context.CreditTransactions.Add(transaction);
        await context.SaveChangesAsync(ct).ConfigureAwait(false);

        LogCreditRefunded(credit.Id, userId, quizId, balanceAfter);

        return Result.Success();
    }

    public async Task<Result<Credit>> GrantCreditAsync(
        Guid userId,
        string source,
        string? externalReference = null,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        var credit = new Credit
        {
            UserId = userId,
            ExpiresAt = now.Add(Credit.DefaultExpirationPeriod),
            IsUsed = false,
            Source = source,
            ExternalReference = externalReference
        };

        context.Credits.Add(credit);

        // Get current balance for transaction logging
        var currentBalance = await context.Credits
            .CountAsync(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now, ct)
            .ConfigureAwait(false);

        var balanceAfter = currentBalance + 1;

        // Log the transaction
        var description = source switch
        {
            "registration_bonus" => "Welcome bonus credit",
            "purchase" => "Purchased credit",
            "admin_grant" => "Admin granted credit",
            "refund" => "Refunded credit",
            _ => $"Credit granted: {source}"
        };

        var transaction = new CreditTransaction
        {
            UserId = userId,
            CreditId = credit.Id,
            Type = CreditTransactionType.Grant,
            Amount = 1,
            BalanceAfter = balanceAfter,
            Timestamp = now,
            Description = description,
            ExternalReference = externalReference
        };

        context.CreditTransactions.Add(transaction);
        await context.SaveChangesAsync(ct).ConfigureAwait(false);

        LogCreditGranted(credit.Id, userId, source, balanceAfter);

        return credit;
    }

    public async Task<DateTimeOffset?> GetLastQuizGenerationTimeAsync(Guid userId, CancellationToken ct = default)
    {
        return await context.CreditTransactions
            .Where(t => t.UserId == userId && t.Type == CreditTransactionType.Use)
            .OrderByDescending(t => t.Timestamp)
            .Select(t => (DateTimeOffset?)t.Timestamp)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<Result> CanGenerateQuizAsync(Guid userId, int rateLimitMinutes = 30, CancellationToken ct = default)
    {
        // Check available credits
        var availableCredits = await GetAvailableCreditsAsync(userId, ct).ConfigureAwait(false);
        if (availableCredits <= 0)
        {
            return Result.Failure(CreditErrors.InsufficientCredits);
        }

        // Check rate limit
        var lastGeneration = await GetLastQuizGenerationTimeAsync(userId, ct).ConfigureAwait(false);
        if (lastGeneration.HasValue)
        {
            var timeSinceLastGeneration = DateTimeOffset.UtcNow - lastGeneration.Value;
            if (timeSinceLastGeneration.TotalMinutes < rateLimitMinutes)
            {
                LogUserRateLimited(userId, lastGeneration.Value, timeSinceLastGeneration.TotalMinutes);
                return Result.Failure(CreditErrors.RateLimitExceeded);
            }
        }

        return Result.Success();
    }

    public async Task<Result<int>> RemoveCreditsAsync(Guid userId, int count, CancellationToken ct = default)
    {
        if (count <= 0)
        {
            return Result.Failure<int>(new ApplicationError("InvalidCount", "Count must be greater than 0"));
        }

        var now = DateTimeOffset.UtcNow;

        // Get the oldest available credits (FIFO - oldest first)
        var creditsToRemove = await context.Credits
            .Where(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now)
            .OrderBy(c => c.ExpiresAt)
            .Take(count)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (creditsToRemove.Count == 0)
        {
            LogNoCreditsToRemove(userId, count);
            return 0; // No credits to remove, but not an error
        }

        var removedCount = creditsToRemove.Count;

        // Remove the credits from the database
        context.Credits.RemoveRange(creditsToRemove);

        // Get current balance for transaction logging (after removal)
        var balanceAfter = await context.Credits
            .CountAsync(c => c.UserId == userId && !c.IsUsed && c.ExpiresAt > now && !creditsToRemove.Select(cr => cr.Id).Contains(c.Id), ct)
            .ConfigureAwait(false);

        // Log transactions for each removed credit
        foreach (var credit in creditsToRemove)
        {
            var transaction = new CreditTransaction
            {
                UserId = userId,
                CreditId = credit.Id,
                Type = CreditTransactionType.Revoke,
                Amount = -1,
                BalanceAfter = balanceAfter,
                Timestamp = now,
                Description = "Admin removed credit"
            };

            context.CreditTransactions.Add(transaction);
        }

        await context.SaveChangesAsync(ct).ConfigureAwait(false);

        LogCreditsRemoved(userId, removedCount, balanceAfter);

        return removedCount;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "User {UserId} attempted to use credit but has none available")]
    private partial void LogNoCreditsAvailable(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} used credit {CreditId} for quiz {QuizId}. Balance: {Balance}")]
    private partial void LogCreditUsed(Guid userId, Guid creditId, Guid quizId, int balance);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Attempted to refund credit for quiz {QuizId} but no credit found for user {UserId}")]
    private partial void LogRefundCreditNotFound(Guid quizId, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refunded credit {CreditId} for user {UserId} due to failed quiz {QuizId}. Balance: {Balance}")]
    private partial void LogCreditRefunded(Guid creditId, Guid userId, Guid quizId, int balance);

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted credit {CreditId} to user {UserId} (source: {Source}). Balance: {Balance}")]
    private partial void LogCreditGranted(Guid creditId, Guid userId, string source, int balance);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User {UserId} rate limited. Last generation: {LastGeneration}, Minutes since: {Minutes}")]
    private partial void LogUserRateLimited(Guid userId, DateTimeOffset lastGeneration, double minutes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Attempted to remove {Count} credits from user {UserId} but no credits available")]
    private partial void LogNoCreditsToRemove(Guid userId, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed {Count} credits from user {UserId}. Balance: {Balance}")]
    private partial void LogCreditsRemoved(Guid userId, int count, int balance);
}
