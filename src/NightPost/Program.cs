using System;

using NightPost.Configuration;
using NightPost.Models;
using NightPost.Services;
using NightPost.UI;

namespace NightPost;

/// <summary>
/// Application entry point for the NightPost Linux terminal mail client.
/// </summary>
public static class Program
{
    /// <summary>
    /// Main entry method for NightPost.
    /// </summary>
    /// <param name="args">Command-line arguments. Pass an optional account name or --help / --list.</param>
    /// <returns>Zero on success; non-zero on error.</returns>
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        AppConfig config = AppConfig.Load(out string configFilePath);
        IAccountResolver accountResolver = new AccountResolver(config);
        IThemeManager themeManager = new ThemeManager(config, configFilePath);
        IMaildirService maildirService = new MaildirService(config);
        IThreadBuilder threadBuilder = new ThreadBuilder();
        ISendmailService sendmailService = new SendmailService(config, maildirService);

        string? cliAccountArg = null;
        if (args.Length > 0)
        {
            string firstArg = args[0].Trim();
            if (string.Equals(firstArg, "--help", StringComparison.OrdinalIgnoreCase)
                || string.Equals(firstArg, "-h", StringComparison.OrdinalIgnoreCase))
            {
                PrintHelp();
                return 0;
            }

            if (string.Equals(firstArg, "--list", StringComparison.OrdinalIgnoreCase)
                || string.Equals(firstArg, "-l", StringComparison.OrdinalIgnoreCase))
            {
                return PrintAccountSummary(accountResolver, maildirService, threadBuilder, firstArg);
            }

            cliAccountArg = firstArg;
        }

        using var app = new TuiApplication(
            config,
            accountResolver,
            themeManager,
            maildirService,
            threadBuilder,
            sendmailService);

        return app.Run(cliAccountArg);
    }

    /// <summary>
    /// Prints CLI usage instructions to standard output.
    /// </summary>
    private static void PrintHelp()
    {
        Console.WriteLine("NightPost — Blade Runner 2049 Linux Maildir & Mbox TUI (.NET 10)");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  nightpost (or np)          Auto-detect account (via ~/Maildir or /etc/aliases) and open TUI");
        Console.WriteLine("  nightpost <account>        Open TUI for a specific account (e.g. joi@wallace.com)");
        Console.WriteLine("  nightpost --list           List discovered accounts and threaded inbox preview");
        Console.WriteLine("  nightpost --help           Show this help message");
    }

    /// <summary>
    /// Prints a non-interactive diagnostic summary of discovered accounts and threaded messages.
    /// </summary>
    private static int PrintAccountSummary(
        IAccountResolver accountResolver,
        IMaildirService maildirService,
        IThreadBuilder threadBuilder,
        string? arg)
    {
        var accounts = accountResolver.DiscoverAccounts();
        MailAccount? defaultAccount = accountResolver.ResolveStartupAccount(null, accounts);

        Console.WriteLine($"Discovered {accounts.Count} Maildir account(s):");
        foreach (MailAccount account in accounts)
        {
            bool isDefault = defaultAccount is not null
                && string.Equals(defaultAccount.EmailAddress, account.EmailAddress, StringComparison.OrdinalIgnoreCase);
            string marker = isDefault ? " [auto-detected default]" : string.Empty;

            var inbox = maildirService.LoadMailboxItems(account, out var sent);
            var threaded = threadBuilder.BuildThreadedDisplayList(inbox, sent);
            Console.WriteLine($"  - {account.EmailAddress} ({account.MaildirPath}) -> {threaded.Count} threaded item(s){marker}");

            foreach (MailItem item in threaded)
            {
                string unreadFlag = item.IsUnread ? "*" : " ";
                Console.WriteLine($"      #{item.SequentialId,3}{unreadFlag} | {item.ThreadPrefix}{item.Subject} | {item.FromDisplay} | {item.Date:yyyy-MM-dd HH:mm}");
            }
        }

        return 0;
    }
}
