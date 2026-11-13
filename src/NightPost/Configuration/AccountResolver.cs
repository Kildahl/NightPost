using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NightPost.Models;

namespace NightPost.Configuration;

/// <summary>
/// Discovers local Maildir++ accounts under /var/mail/vhosts, ~/Maildir, and the root mbox spool (/var/mail/mail),
/// and resolves the default account via /etc/aliases.
/// </summary>
public sealed class AccountResolver : IAccountResolver
{
    private readonly AppConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountResolver"/> class.
    /// </summary>
    /// <param name="config">The application configuration.</param>
    public AccountResolver(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
    }

    /// <inheritdoc />
    public IReadOnlyList<MailAccount> DiscoverAccounts()
    {
        var accounts = new List<MailAccount>();

        string homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(homeDir))
        {
            string homeMaildir = Path.Combine(homeDir, "Maildir");
            if (IsValidMaildir(homeMaildir))
            {
                string userName = Environment.UserName;
                accounts.Add(new MailAccount(userName, ResolveDisplayName(userName), homeMaildir, isMbox: false));
            }
        }

        string? envMail = Environment.GetEnvironmentVariable("MAIL");
        if (!string.IsNullOrWhiteSpace(envMail))
        {
            if (IsValidMaildir(envMail) && !accounts.Any(a => string.Equals(a.MaildirPath, envMail, StringComparison.Ordinal)))
            {
                string userName = Environment.UserName;
                accounts.Add(new MailAccount(userName, ResolveDisplayName(userName), envMail, isMbox: false));
            }
            else if (File.Exists(envMail) && CanReadFile(envMail))
            {
                string userName = Environment.UserName;
                if (!accounts.Any(a => a.IsMbox && string.Equals(a.EmailAddress, userName, StringComparison.OrdinalIgnoreCase)))
                {
                    accounts.Add(new MailAccount(userName, ResolveDisplayName(userName), envMail, isMbox: true));
                }
            }
        }

        try
        {
            if (Directory.Exists(_config.VhostsRootPath))
            {
                string[] domainDirs = Directory.GetDirectories(_config.VhostsRootPath);
                Array.Sort(domainDirs, StringComparer.OrdinalIgnoreCase);

                foreach (string domainDir in domainDirs)
                {
                    string domainName = Path.GetFileName(domainDir);
                    string[] userDirs = Directory.GetDirectories(domainDir);
                    Array.Sort(userDirs, StringComparer.OrdinalIgnoreCase);

                    foreach (string userDir in userDirs)
                    {
                        string userPart = Path.GetFileName(userDir);
                        string maildirPath = Path.Combine(userDir, "Maildir");
                        if (IsValidMaildir(maildirPath))
                        {
                            string email = $"{userPart}@{domainName}";
                            accounts.Add(new MailAccount(email, ResolveDisplayName(email), maildirPath, isMbox: false));
                        }
                    }
                }
            }
        }
        catch (Exception)
        {
            // Ignore access errors on vhosts if running as unprivileged user
        }

        foreach (string spoolDir in new[] { "/var/mail", "/var/spool/mail" })
        {
            try
            {
                if (!Directory.Exists(spoolDir))
                {
                    continue;
                }

                string[] files = Directory.GetFiles(spoolDir);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    string fileName = Path.GetFileName(file);
                    if (fileName.StartsWith('.') || string.Equals(fileName, "vhosts", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!CanReadFile(file))
                    {
                        continue;
                    }

                    string accountName = string.Equals(fileName, "mail", StringComparison.OrdinalIgnoreCase) ? "root" : fileName;
                    if (!accounts.Any(a => a.IsMbox && string.Equals(a.EmailAddress, accountName, StringComparison.OrdinalIgnoreCase)))
                    {
                        accounts.Add(new MailAccount(accountName, ResolveDisplayName(accountName), file, isMbox: true));
                    }
                }
            }
            catch (Exception)
            {
                // Ignore access errors on spools
            }
        }

        if (!string.IsNullOrWhiteSpace(_config.RootMboxPath) && File.Exists(_config.RootMboxPath) && CanReadFile(_config.RootMboxPath))
        {
            if (!accounts.Any(a => a.IsMbox && string.Equals(a.EmailAddress, "root", StringComparison.OrdinalIgnoreCase)))
            {
                accounts.Add(new MailAccount("root", ResolveDisplayName("root"), _config.RootMboxPath, isMbox: true));
            }
        }

        return accounts;
    }

    /// <inheritdoc />
    public MailAccount? ResolveStartupAccount(string? cliAccountArgument, IReadOnlyList<MailAccount> accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);

        if (accounts.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(cliAccountArgument))
        {
            string query = cliAccountArgument.Trim();

            if (string.Equals(query, "root", StringComparison.OrdinalIgnoreCase)
                || string.Equals(query, "mail", StringComparison.OrdinalIgnoreCase)
                || string.Equals(query, _config.RootMboxPath, StringComparison.OrdinalIgnoreCase))
            {
                MailAccount? mboxAccount = accounts.FirstOrDefault(a => a.IsMbox);
                if (mboxAccount is not null)
                {
                    return mboxAccount;
                }
            }

            MailAccount? exact = accounts.FirstOrDefault(
                a => string.Equals(a.EmailAddress, query, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                return exact;
            }

            List<MailAccount> partialMatches = accounts
                .Where(a => a.EmailAddress.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || a.MaildirPath.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (partialMatches.Count == 1)
            {
                return partialMatches[0];
            }

            return null;
        }

        string currentUser = Environment.UserName;

        if (!string.IsNullOrWhiteSpace(_config.DefaultAccount))
        {
            string configured = _config.DefaultAccount.Trim();
            MailAccount? configuredMatch = accounts.FirstOrDefault(
                a => string.Equals(a.EmailAddress, configured, StringComparison.OrdinalIgnoreCase));
            if (configuredMatch is not null)
            {
                return configuredMatch;
            }
        }

        MailAccount? ownSpool = accounts.FirstOrDefault(
            a => a.IsMbox && string.Equals(a.EmailAddress, currentUser, StringComparison.OrdinalIgnoreCase));
        if (ownSpool is not null)
        {
            return ownSpool;
        }

        string homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(homeDir))
        {
            string homeMaildir = Path.Combine(homeDir, "Maildir");
            MailAccount? homeMatch = accounts.FirstOrDefault(
                a => !a.IsMbox && string.Equals(a.MaildirPath, homeMaildir, StringComparison.Ordinal));
            if (homeMatch is not null)
            {
                return homeMatch;
            }
        }

        List<MailAccount> aliasMatches = ResolveFromAliasesFile(currentUser, accounts);
        if (aliasMatches.Count == 1)
        {
            return aliasMatches[0];
        }

        if (aliasMatches.Count > 1)
        {
            return null;
        }

        List<MailAccount> userMatches = accounts
            .Where(a => !a.IsMbox && (string.Equals(a.EmailAddress, currentUser, StringComparison.OrdinalIgnoreCase)
                || a.EmailAddress.StartsWith(currentUser + "@", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (userMatches.Count == 1)
        {
            return userMatches[0];
        }

        return null;
    }

    /// <summary>
    /// Parses /etc/aliases to find Maildir accounts mapped to the specified Linux user.
    /// </summary>
    /// <param name="linuxUser">The Linux username (e.g., root).</param>
    /// <param name="accounts">The discovered accounts.</param>
    /// <returns>The list of matching <see cref="MailAccount"/> instances.</returns>
    private List<MailAccount> ResolveFromAliasesFile(string linuxUser, IReadOnlyList<MailAccount> accounts)
    {
        var matches = new List<MailAccount>();
        if (!File.Exists(_config.AliasesFilePath))
        {
            return matches;
        }

        try
        {
            string[] lines = File.ReadAllLines(_config.AliasesFilePath);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                int colonIndex = line.IndexOf(':');
                if (colonIndex <= 0)
                {
                    continue;
                }

                string aliasKey = line.Substring(0, colonIndex).Trim();
                if (!string.Equals(aliasKey, linuxUser, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string targetsPart = line.Substring(colonIndex + 1);
                string[] targets = targetsPart.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                foreach (string target in targets)
                {
                    MailAccount? matchedAccount = accounts.FirstOrDefault(
                        a => !a.IsMbox && string.Equals(a.EmailAddress, target, StringComparison.OrdinalIgnoreCase));
                    if (matchedAccount is not null && !matches.Contains(matchedAccount))
                    {
                        matches.Add(matchedAccount);
                    }
                }
            }
        }
        catch (Exception)
        {
            // Ignore read errors on /etc/aliases and fall back to picker.
        }

        return matches;
    }

    /// <summary>
    /// Checks whether a directory contains standard Maildir subdirectories (cur and new).
    /// </summary>
    /// <param name="path">The directory path to check.</param>
    /// <returns>True if the path is a valid Maildir; otherwise false.</returns>
    private static bool IsValidMaildir(string path)
    {
        return Directory.Exists(path)
            && Directory.Exists(Path.Combine(path, "cur"))
            && Directory.Exists(Path.Combine(path, "new"));
    }

    /// <summary>
    /// Resolves a human-readable display name for an email address from configuration.
    /// </summary>
    /// <param name="emailAddress">The email address to look up.</param>
    /// <returns>The configured display name or a sensible default.</returns>
    private string ResolveDisplayName(string emailAddress)
    {
        if (_config.DisplayNames.TryGetValue(emailAddress, out string? displayName)
            && !string.IsNullOrWhiteSpace(displayName))
        {
            return displayName;
        }

        return emailAddress;
    }

    /// <summary>
    /// Checks whether the current process has read permissions for the specified file.
    /// </summary>
    /// <param name="path">The file path to test.</param>
    /// <returns>True if the file can be opened for reading; otherwise false.</returns>
    private static bool CanReadFile(string path)
    {
        try
        {
            using FileStream _ = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
