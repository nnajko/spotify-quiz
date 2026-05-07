namespace SharedKernel.Errors;

public static class TagErrors
{
    public static readonly ApplicationError NotFound = new("Tag.NotFound", "Tag not found.");
    public static readonly ApplicationError SlugTaken = new("Tag.SlugTaken", "A tag with that slug already exists.");
    public static readonly ApplicationError InvalidSlug = new("Tag.InvalidSlug", "Slug must contain only lowercase letters, numbers, and hyphens.");
    public static readonly ApplicationError NameRequired = new("Tag.NameRequired", "Tag name is required.");
    public static readonly ApplicationError TooManyTags = new("Tag.TooManyTags", "A quiz can have at most 8 tags.");
    public static readonly ApplicationError TagInactive = new("Tag.TagInactive", "One or more selected tags are no longer active.");
}
