namespace HiTechCloud.VisualStudio;

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using HiTechCloud.Core;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Documents;
using Microsoft.VisualStudio.Extensibility.Shell;
using Microsoft.VisualStudio.ProjectSystem.Query;

/// <summary>User flows shared by menu commands and tool window buttons.</summary>
internal static class Workflows
{
    private enum McpChoice
    {
        Cancel,
        User,
        SolutionUser,
        Solution,
    }

    private enum SignInChoice
    {
        Cancel,
        Paste,
        Create,
    }

    public static void OpenUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
    }

    public static async Task<bool> SignInAsync(VisualStudioExtensibility extensibility, HiTechCloudSession session, CancellationToken cancellationToken)
    {
        ShellExtensibility shell = extensibility.Shell();
        SignInChoice choice = await shell.ShowPromptAsync(
            Strings.SignInPrompt,
            new PromptOptions<SignInChoice>
            {
                Choices =
                {
                    { Strings.SignInPasteToken, SignInChoice.Paste },
                    { Strings.SignInCreateToken, SignInChoice.Create },
                    { Strings.SignInCancel, SignInChoice.Cancel },
                },
                DismissedReturns = SignInChoice.Cancel,
                Title = Strings.Title,
            },
            cancellationToken);
        if (choice == SignInChoice.Cancel)
        {
            return false;
        }

        if (choice == SignInChoice.Create)
        {
            OpenUrl(Endpoints.Portal + "/clientarea/");
        }

        string? token = await shell.ShowPromptAsync(Strings.TokenPrompt, new InputPromptOptions { Title = Strings.Title }, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        try
        {
            ClientDetails details = await session.SignInWithTokenAsync(token, cancellationToken);
            await shell.ShowPromptAsync(Strings.Format(Strings.SignedInAs, details.DisplayName), PromptOptions.OK with { Title = Strings.Title }, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is ApiException || ex is NetworkException || ex is ArgumentException)
        {
            await shell.ShowPromptAsync(HiTechCloudSession.Describe(ex), PromptOptions.ErrorConfirm with { Title = Strings.Title }, cancellationToken);
            return false;
        }
    }

    public static async Task SignOutAsync(VisualStudioExtensibility extensibility, HiTechCloudSession session, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn)
        {
            return;
        }

        if (await extensibility.Shell().ShowPromptAsync(Strings.SignOutConfirm, PromptOptions.OKCancel with { Title = Strings.Title }, cancellationToken))
        {
            await session.SignOutAsync(cancellationToken);
        }
    }

    public static async Task CallApiAsync(VisualStudioExtensibility extensibility, HiTechCloudSession session, OutputChannel? output, CancellationToken cancellationToken)
    {
        ShellExtensibility shell = extensibility.Shell();
        if (!session.IsSignedIn && !await SignInAsync(extensibility, session, cancellationToken))
        {
            return;
        }

        string? input = await shell.ShowPromptAsync(Strings.CallApiPrompt, new InputPromptOptions { Title = Strings.Title, DefaultText = "/details" }, cancellationToken);
        if (string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        try
        {
            ApiCall call = ApiCall.Parse(input);
            if (call.IsWrite && !await shell.ShowPromptAsync(Strings.Format(Strings.CallApiConfirmWrite, call), PromptOptions.OKCancel.WithCancelAsDefault() with { Title = Strings.Title }, cancellationToken))
            {
                return;
            }

            var watch = Stopwatch.StartNew();
            JsonNode? result = await session.Client.SendAsync(call.Method, call.Path, call.Body, cancellationToken, retry: !call.IsWrite || call.Method == HttpMethod.Put || call.Method == HttpMethod.Delete);
            if (output is not null)
            {
                await output.WriteLineAsync($"> {call}  ({Strings.Format(Strings.CallApiDone, call, watch.ElapsedMilliseconds)})");
                await output.WriteLineAsync(ApiCall.Format(result));
            }
        }
        catch (Exception ex) when (ex is ApiException || ex is NetworkException || ex is FormatException)
        {
            if (output is not null)
            {
                await output.WriteLineAsync("! " + HiTechCloudSession.Describe(ex));
            }

            await shell.ShowPromptAsync(HiTechCloudSession.Describe(ex), PromptOptions.ErrorConfirm with { Title = Strings.Title }, cancellationToken);
        }
    }

    public static async Task ConnectMcpAsync(VisualStudioExtensibility extensibility, CancellationToken cancellationToken)
    {
        ShellExtensibility shell = extensibility.Shell();
        McpChoice choice = await shell.ShowPromptAsync(
            Strings.McpScopePrompt,
            new PromptOptions<McpChoice>
            {
                Choices =
                {
                    { Strings.McpScopeUser, McpChoice.User },
                    { Strings.McpScopeSolutionUser, McpChoice.SolutionUser },
                    { Strings.McpScopeSolution, McpChoice.Solution },
                },
                DismissedReturns = McpChoice.Cancel,
                Title = Strings.Title,
            },
            cancellationToken);
        McpConfigScope scope;
        switch (choice)
        {
            case McpChoice.User:
                scope = McpConfigScope.User;
                break;
            case McpChoice.SolutionUser:
                scope = McpConfigScope.SolutionUser;
                break;
            case McpChoice.Solution:
                scope = McpConfigScope.Solution;
                break;
            default:
                return;
        }

        string? solutionDirectory = null;
        if (scope != McpConfigScope.User)
        {
            solutionDirectory = await GetSolutionDirectoryAsync(extensibility, cancellationToken);
            if (solutionDirectory is null)
            {
                await shell.ShowPromptAsync(Strings.McpNeedsSolution, PromptOptions.ErrorConfirm with { Title = Strings.Title }, cancellationToken);
                return;
            }
        }

        string path = McpConfig.FilePath(scope, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), solutionDirectory);
        McpMergeResult result;
        try
        {
            result = McpConfig.WriteFile(path);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            await shell.ShowPromptAsync(ex.Message, PromptOptions.ErrorConfirm with { Title = Strings.Title }, cancellationToken);
            return;
        }

        string message = result.Status switch
        {
            McpMergeStatus.Invalid => Strings.Format(Strings.McpInvalid, path, McpConfig.Snippet()),
            McpMergeStatus.Unchanged => Strings.Format(Strings.McpUnchanged, path),
            _ => Strings.Format(Strings.McpAdded, path),
        };
        await shell.ShowPromptAsync(message, (result.Status == McpMergeStatus.Invalid ? PromptOptions.AlertConfirm : PromptOptions.OK) with { Title = Strings.Title }, cancellationToken);
    }

    private static async Task<string?> GetSolutionDirectoryAsync(VisualStudioExtensibility extensibility, CancellationToken cancellationToken)
    {
        var solutions = await extensibility.Workspaces().QuerySolutionAsync(s => s.With(x => x.Path), cancellationToken);
        string? solutionPath = solutions.FirstOrDefault()?.Path;
        if (string.IsNullOrEmpty(solutionPath))
        {
            return null;
        }

        return Directory.Exists(solutionPath) ? solutionPath : Path.GetDirectoryName(solutionPath);
    }
}
