namespace SharedKernel.Errors;

public static class TriviaErrors
{
    public static readonly ApplicationError InvalidTopic = new(
        "Trivia.InvalidTopic",
        "Write a topic of 2–200 characters.");

    public static readonly ApplicationError TopicNotAllowed = new(
        "Trivia.TopicNotAllowed",
        "That topic can't be used. Try another one.");

    public static readonly ApplicationError TooFewValidQuestions = new(
        "Trivia.TooFewValidQuestions",
        "The AI couldn't write enough good questions on that topic. Try a broader topic.");

    public static readonly ApplicationError InvalidQuestion = new(
        "Trivia.InvalidQuestion",
        "A question needs text, one correct answer and three different wrong answers.");
}
