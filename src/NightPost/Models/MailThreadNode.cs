using System;
using System.Collections.Generic;

namespace NightPost.Models;

/// <summary>
/// Represents a node in a hierarchical email conversation thread.
/// </summary>
public sealed class MailThreadNode
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MailThreadNode"/> class.
    /// </summary>
    /// <param name="mail">The mail item at this node.</param>
    public MailThreadNode(MailItem mail)
    {
        ArgumentNullException.ThrowIfNull(mail);
        Mail = mail;
    }

    /// <summary>
    /// Gets the email message associated with this thread node.
    /// </summary>
    public MailItem Mail { get; }

    /// <summary>
    /// Gets the child reply nodes nested directly under this message.
    /// </summary>
    public List<MailThreadNode> Children { get; } = new List<MailThreadNode>();

    /// <summary>
    /// Gets or sets the latest timestamp among this node and all of its descendants.
    /// </summary>
    public DateTimeOffset LatestThreadActivity { get; set; }
}
