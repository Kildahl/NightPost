using System.Collections.Generic;

using NightPost.Models;

namespace NightPost.Services;

/// <summary>
/// Builds nested conversation threads from inbox and sent messages and assigns sequential numeric IDs.
/// </summary>
public interface IThreadBuilder
{
    /// <summary>
    /// Organizes inbox messages and matching sent replies into a flattened display list of nested threads with sequential IDs (1..N).
    /// </summary>
    /// <param name="inboxItems">The messages in the account's Inbox (new/ and cur/).</param>
    /// <param name="sentItems">The messages in the account's .Sent folder.</param>
    /// <returns>The ordered list of <see cref="MailItem"/> instances ready for display in the inbox view.</returns>
    IReadOnlyList<MailItem> BuildThreadedDisplayList(
        IReadOnlyList<MailItem> inboxItems,
        IReadOnlyList<MailItem> sentItems);
}
