namespace SharedKernel.Errors;

public static class CollectionErrors
{
    public static readonly ApplicationError NotFound = new("Collection.NotFound", "Collection not found.");
}
