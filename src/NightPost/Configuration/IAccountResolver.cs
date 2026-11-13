using System.Collections.Generic;

using NightPost.Models;

namespace NightPost.Configuration;

/// <summary>
/// Discovers local Maildir accounts and resolves the initial account based on CLI arguments, ~/Maildir, or /etc/aliases.
/// </summary>
public interface IAccountResolver
{
    /// <summary>
    /// Discovers all available Maildir accounts on the system.
    /// </summary>
    /// <returns>A list of discovered <see cref="MailAccount"/> instances.</returns>
    IReadOnlyList<MailAccount> DiscoverAccounts();

    /// <summary>
    /// Resolves the initial account to open on startup, or returns null if the account picker should be displayed.
    /// </summary>
    /// <param name="cliAccountArgument">Optional CLI argument specifying an account or domain.</param>
    /// <param name="accounts">The list of discovered accounts.</param>
    /// <returns>The resolved <see cref="MailAccount"/>, or null if ambiguous/unmatched.</returns>
    MailAccount? ResolveStartupAccount(string? cliAccountArgument, IReadOnlyList<MailAccount> accounts);
}
