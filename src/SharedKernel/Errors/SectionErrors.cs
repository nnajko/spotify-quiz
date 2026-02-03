namespace SharedKernel.Errors;

public static class SectionErrors
{
    public static readonly ApplicationError NotFound = new("Section.NotFound", "Section with the given id does not exist.");
}
