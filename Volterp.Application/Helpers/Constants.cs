namespace Volterp.Application.Helpers;

public static class Constants
{
    public const string CodeRequiredMessage = "The code is required.";
    public const string CodeAlreadyInUseMessage = "The code is already in use.";
    public const string ParentNotFoundMessage = "The parent account not found.";
    public const string ChildCodeMustStartWithParentMessage = "The child code must start with the parent code.";
    public const string AccountNotFoundMessage = "Account not found.";
    public const string AccountHasChildrenMessage = "The account cannot be deleted because it has child accounts.";
    public const string AccountCannotBeItsOwnParentMessage = "The account cannot be its own parent.";
    public const string IdMustNotBeEmptyMessage = "The id must not be empty.";
}
