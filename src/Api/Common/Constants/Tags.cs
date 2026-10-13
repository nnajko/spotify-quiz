namespace Api.Common.Constants;

internal abstract class Tags
{
    public const string Songs = nameof(Songs);
    public const string Users = nameof(Users);
    public const string Questions = nameof(Questions);
    public const string Sections = nameof(Sections);
    public const string Quizzes = nameof(Quizzes);
    public const string Credits = nameof(Credits);
    public const string Payments = nameof(Payments);
    public const string Admin = nameof(Admin);
    public const string Contact = nameof(Contact);
    public const string Banners = nameof(Banners);
    public const string Playlists = nameof(Playlists);
    public const string Daily = nameof(Daily);
    public const string LiveGames = nameof(LiveGames);
    /// <summary>Swagger tag for /api/tags and /api/admin/tags endpoints.</summary>
    public const string TagsGroup = "Tags";
}