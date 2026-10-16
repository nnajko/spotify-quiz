namespace SharedKernel.Errors;

public static class LiveGameErrors
{
    public static readonly ApplicationError NotFound = new(
        "LiveGame.NotFound",
        "No game was found with that code.");

    public static readonly ApplicationError GameFull = new(
        "LiveGame.GameFull",
        "This game is full.");

    public static readonly ApplicationError GameFinished = new(
        "LiveGame.GameFinished",
        "This game has already finished.");

    public static readonly ApplicationError InvalidNickname = new(
        "LiveGame.InvalidNickname",
        "Nickname must be between 1 and 20 characters.");

    public static readonly ApplicationError NicknameTaken = new(
        "LiveGame.NicknameTaken",
        "That nickname is already taken in this game.");

    public static readonly ApplicationError InvalidTeam = new(
        "LiveGame.InvalidTeam",
        "Please choose one of the game's teams.");

    public static readonly ApplicationError InvalidTeams = new(
        "LiveGame.InvalidTeams",
        "Provide 2-8 unique team names of at most 24 characters.");

    public static readonly ApplicationError PlayerNotFound = new(
        "LiveGame.PlayerNotFound",
        "Player not found in this game.");

    public static readonly ApplicationError InvalidPhase = new(
        "LiveGame.InvalidPhase",
        "That action isn't possible right now.");

    public static readonly ApplicationError AnswersClosed = new(
        "LiveGame.AnswersClosed",
        "Answers are closed for this question.");

    public static readonly ApplicationError AlreadyAnswered = new(
        "LiveGame.AlreadyAnswered",
        "You have already answered this question.");

    public static readonly ApplicationError InvalidAdjustment = new(
        "LiveGame.InvalidAdjustment",
        "Score adjustments must be between -100 and 100.");

    public static readonly ApplicationError NoQuestions = new(
        "LiveGame.NoQuestions",
        "This quiz has no questions to play.");

    public static readonly ApplicationError TooManyActiveGames = new(
        "LiveGame.TooManyActiveGames",
        "You already have the maximum number of active games. End one before starting another.");

    public static readonly ApplicationError NotAuthorized = new(
        "LiveGame.NotAuthorized",
        "You are not allowed to control this game.");

    public static readonly ApplicationError RateLimited = new(
        "LiveGame.RateLimited",
        "Too many attempts. Please wait a moment and try again.");

    public static readonly ApplicationError InvalidAnswer = new(
        "LiveGame.InvalidAnswer",
        "That answer doesn't fit this question.");

    public static readonly ApplicationError NotEnoughSongsForParty = new(
        "LiveGame.NotEnoughSongsForParty",
        "Party mode needs more songs with a preview clip.");

    public static readonly ApplicationError PartyNotForTrivia = new(
        "LiveGame.PartyNotForTrivia",
        "Party mode is only for music quizzes.");
}
