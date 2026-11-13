using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using NightPost.Models;

namespace NightPost.Services;

/// <summary>
/// Implements RFC 5322 Message-ID / In-Reply-To / References and normalized Subject email threading.
/// </summary>
public sealed class ThreadBuilder : IThreadBuilder
{
    private static readonly Regex ReplyPrefixRegex = new Regex(
        @"^(\s*(re|sv|fw|fwd|aw)\s*(\[\d+\])?\s*:\s*)+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <inheritdoc />
    public IReadOnlyList<MailItem> BuildThreadedDisplayList(
        IReadOnlyList<MailItem> inboxItems,
        IReadOnlyList<MailItem> sentItems)
    {
        ArgumentNullException.ThrowIfNull(inboxItems);
        ArgumentNullException.ThrowIfNull(sentItems);

        if (inboxItems.Count == 0)
        {
            return Array.Empty<MailItem>();
        }

        var inboxIds = new HashSet<string>(
            inboxItems.Select(m => m.MessageId),
            StringComparer.OrdinalIgnoreCase);

        var inboxSubjects = new HashSet<string>(
            inboxItems.Select(m => NormalizeSubject(m.Subject)).Where(s => !string.IsNullOrEmpty(s)),
            StringComparer.OrdinalIgnoreCase);

        var combined = new List<MailItem>(inboxItems);

        foreach (MailItem sent in sentItems)
        {
            if (inboxIds.Contains(sent.MessageId))
            {
                continue;
            }

            bool matchesById = (!string.IsNullOrEmpty(sent.InReplyTo) && inboxIds.Contains(sent.InReplyTo))
                || sent.References.Any(r => inboxIds.Contains(r));

            string normSubject = NormalizeSubject(sent.Subject);
            bool matchesBySubject = !string.IsNullOrEmpty(normSubject)
                && IsReplySubject(sent.Subject)
                && inboxSubjects.Contains(normSubject);

            if (matchesById || matchesBySubject)
            {
                combined.Add(sent);
                inboxIds.Add(sent.MessageId);
            }
        }

        var nodesById = new Dictionary<string, MailThreadNode>(StringComparer.OrdinalIgnoreCase);
        var allNodes = new List<MailThreadNode>(combined.Count);

        foreach (MailItem mail in combined.OrderBy(m => m.Date))
        {
            var node = new MailThreadNode(mail);
            allNodes.Add(node);
            if (!nodesById.ContainsKey(mail.MessageId))
            {
                nodesById[mail.MessageId] = node;
            }
        }

        var rootNodes = new List<MailThreadNode>();
        var earliestBySubject = new Dictionary<string, MailThreadNode>(StringComparer.OrdinalIgnoreCase);

        foreach (MailThreadNode node in allNodes)
        {
            MailThreadNode? parentNode = FindParentNode(node.Mail, nodesById);

            string normSubject = NormalizeSubject(node.Mail.Subject);
            if (parentNode is null
                && !string.IsNullOrEmpty(normSubject)
                && IsReplySubject(node.Mail.Subject)
                && earliestBySubject.TryGetValue(normSubject, out MailThreadNode? subjectRoot)
                && !ReferenceEquals(subjectRoot, node))
            {
                parentNode = subjectRoot;
            }

            if (parentNode is not null && !ReferenceEquals(parentNode, node) && !CreatesCycle(parentNode, node))
            {
                parentNode.Children.Add(node);
            }
            else
            {
                rootNodes.Add(node);
                if (!string.IsNullOrEmpty(normSubject) && !earliestBySubject.ContainsKey(normSubject))
                {
                    earliestBySubject[normSubject] = node;
                }
            }
        }

        foreach (MailThreadNode root in rootNodes)
        {
            ComputeLatestActivityAndSortChildren(root);
        }

        List<MailThreadNode> sortedRoots = rootNodes
            .OrderByDescending(r => r.LatestThreadActivity)
            .ThenByDescending(r => r.Mail.Date)
            .ToList();

        var displayList = new List<MailItem>(allNodes.Count);
        foreach (MailThreadNode root in sortedRoots)
        {
            FlattenNode(root, depth: 0, indentPrefix: string.Empty, isLastChild: true, displayList);
        }

        for (int i = 0; i < displayList.Count; i++)
        {
            displayList[i].SequentialId = i + 1;
        }

        return displayList;
    }

    /// <summary>
    /// Locates the closest existing parent <see cref="MailThreadNode"/> using In-Reply-To and References headers.
    /// </summary>
    /// <param name="mail">The child mail item.</param>
    /// <param name="nodesById">Lookup dictionary of thread nodes by Message-ID.</param>
    /// <returns>The parent thread node if found; otherwise null.</returns>
    private static MailThreadNode? FindParentNode(
        MailItem mail,
        Dictionary<string, MailThreadNode> nodesById)
    {
        if (!string.IsNullOrEmpty(mail.InReplyTo)
            && nodesById.TryGetValue(mail.InReplyTo, out MailThreadNode? directParent))
        {
            return directParent;
        }

        for (int i = mail.References.Count - 1; i >= 0; i--)
        {
            string refId = mail.References[i];
            if (nodesById.TryGetValue(refId, out MailThreadNode? ancestorNode))
            {
                return ancestorNode;
            }
        }

        return null;
    }

    /// <summary>
    /// Verifies that attaching <paramref name="child"/> under <paramref name="candidateParent"/> does not form a cycle.
    /// </summary>
    /// <param name="candidateParent">The proposed parent node.</param>
    /// <param name="child">The child node being attached.</param>
    /// <returns>True if a cycle would be created; otherwise false.</returns>
    private static bool CreatesCycle(MailThreadNode candidateParent, MailThreadNode child)
    {
        if (ReferenceEquals(candidateParent, child))
        {
            return true;
        }

        foreach (MailThreadNode grandChild in child.Children)
        {
            if (CreatesCycle(candidateParent, grandChild))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Recursively sorts child reply nodes chronologically and computes the latest activity timestamp in the subtree.
    /// </summary>
    /// <param name="node">The current thread node.</param>
    /// <returns>The maximum timestamp across the node and its descendants.</returns>
    private static DateTimeOffset ComputeLatestActivityAndSortChildren(MailThreadNode node)
    {
        DateTimeOffset latest = node.Mail.Date;

        node.Children.Sort((a, b) => a.Mail.Date.CompareTo(b.Mail.Date));

        foreach (MailThreadNode child in node.Children)
        {
            DateTimeOffset childLatest = ComputeLatestActivityAndSortChildren(child);
            if (childLatest > latest)
            {
                latest = childLatest;
            }
        }

        node.LatestThreadActivity = latest;
        return latest;
    }

    /// <summary>
    /// Flattens a thread tree into a sequential list and populates visual tree connectors (├─, └─, │).
    /// </summary>
    /// <param name="node">The thread node to flatten.</param>
    /// <param name="depth">The nesting depth of the node.</param>
    /// <param name="indentPrefix">The accumulated indentation prefix from ancestor branches.</param>
    /// <param name="isLastChild">Whether this node is the last child of its parent.</param>
    /// <param name="output">The target list of flattened <see cref="MailItem"/> items.</param>
    private static void FlattenNode(
        MailThreadNode node,
        int depth,
        string indentPrefix,
        bool isLastChild,
        List<MailItem> output)
    {
        node.Mail.ThreadDepth = depth;
        if (depth == 0)
        {
            node.Mail.ThreadPrefix = string.Empty;
        }
        else
        {
            string connector = isLastChild ? "└─ " : "├─ ";
            node.Mail.ThreadPrefix = indentPrefix + connector;
        }

        output.Add(node.Mail);

        string childIndentPrefix = depth == 0
            ? string.Empty
            : indentPrefix + (isLastChild ? "   " : "│  ");

        for (int i = 0; i < node.Children.Count; i++)
        {
            bool childIsLast = i == node.Children.Count - 1;
            FlattenNode(node.Children[i], depth + 1, childIndentPrefix, childIsLast, output);
        }
    }

    /// <summary>
    /// Determines whether a subject line starts with a reply prefix such as Re: or Sv:.
    /// </summary>
    /// <param name="subject">The raw subject line.</param>
    /// <returns>True if the subject has a reply prefix; otherwise false.</returns>
    private static bool IsReplySubject(string subject)
    {
        return ReplyPrefixRegex.IsMatch(subject);
    }

    /// <summary>
    /// Strips leading Re:/Sv:/Fwd: prefixes from a subject line for fallback thread grouping.
    /// </summary>
    /// <param name="subject">The raw subject line.</param>
    /// <returns>The normalized subject string.</returns>
    private static string NormalizeSubject(string subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            return string.Empty;
        }

        return ReplyPrefixRegex.Replace(subject, string.Empty).Trim();
    }
}
