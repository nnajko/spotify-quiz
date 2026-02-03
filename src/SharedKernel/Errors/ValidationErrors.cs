namespace SharedKernel.Errors;

public static class ValidationErrors
{
    public static ApplicationError ValidationFailed(string details) => 
        new("Validation.Failed", details);
}
