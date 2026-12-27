namespace HiTechCloud.VisualStudio;

using System.Globalization;
using System.Resources;

/// <summary>Localized runtime strings (Strings.resx, Strings.vi.resx).</summary>
internal static class Strings
{
    private static readonly ResourceManager Resources = new("HiTechCloud.VisualStudio.Strings", typeof(Strings).Assembly);

    public static string Title => Get(nameof(Title));
    public static string SignInPrompt => Get(nameof(SignInPrompt));
    public static string SignInCreateToken => Get(nameof(SignInCreateToken));
    public static string SignInPasteToken => Get(nameof(SignInPasteToken));
    public static string SignInCancel => Get(nameof(SignInCancel));
    public static string TokenPrompt => Get(nameof(TokenPrompt));
    public static string SignedInAs => Get(nameof(SignedInAs));
    public static string SignedOut => Get(nameof(SignedOut));
    public static string SignOutConfirm => Get(nameof(SignOutConfirm));
    public static string NotSignedIn => Get(nameof(NotSignedIn));
    public static string Loading => Get(nameof(Loading));
    public static string Loaded => Get(nameof(Loaded));
    public static string CallApiPrompt => Get(nameof(CallApiPrompt));
    public static string CallApiConfirmWrite => Get(nameof(CallApiConfirmWrite));
    public static string CallApiDone => Get(nameof(CallApiDone));
    public static string OutputChannel => Get(nameof(OutputChannel));
    public static string McpScopePrompt => Get(nameof(McpScopePrompt));
    public static string McpScopeUser => Get(nameof(McpScopeUser));
    public static string McpScopeSolutionUser => Get(nameof(McpScopeSolutionUser));
    public static string McpScopeSolution => Get(nameof(McpScopeSolution));
    public static string McpAdded => Get(nameof(McpAdded));
    public static string McpUnchanged => Get(nameof(McpUnchanged));
    public static string McpInvalid => Get(nameof(McpInvalid));
    public static string McpNeedsSolution => Get(nameof(McpNeedsSolution));
    public static string ErrorUnauthorized => Get(nameof(ErrorUnauthorized));
    public static string ErrorForbidden => Get(nameof(ErrorForbidden));
    public static string ErrorRateLimited => Get(nameof(ErrorRateLimited));
    public static string ErrorApi => Get(nameof(ErrorApi));
    public static string ErrorNetwork => Get(nameof(ErrorNetwork));
    public static string Balance => Get(nameof(Balance));
    public static string DueDate => Get(nameof(DueDate));
    public static string Expires => Get(nameof(Expires));
    public static string Department => Get(nameof(Department));
    public static string Records => Get(nameof(Records));

    public static string Format(string template, params object?[] args) => string.Format(CultureInfo.CurrentCulture, template, args);

    private static string Get(string name) => Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
}
