using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using MimeKit;

namespace NightPost.Services;

/// <summary>
/// Low-level, byte-preserving helper for single-file mbox spools such as /var/mail/mail.
/// Messages are handled as raw Latin-1 text chunks so that rewriting the spool never alters message content.
/// </summary>
public static class MboxStore
{
    private static readonly Encoding RawEncoding = Encoding.Latin1;

    /// <summary>
    /// Reads the spool and splits it into raw messages. Each chunk starts with its "From " separator line.
    /// </summary>
    /// <param name="path">The mbox file path.</param>
    /// <returns>The list of raw message chunks (empty if the spool is empty).</returns>
    public static List<string> ReadChunks(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var chunks = new List<string>();
        string content;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream, RawEncoding))
        {
            content = reader.ReadToEnd();
        }

        if (content.Length == 0)
        {
            return chunks;
        }

        var current = new StringBuilder();
        bool previousLineBlank = true;
        int pos = 0;

        while (pos < content.Length)
        {
            int newline = content.IndexOf('\n', pos);
            int end = newline < 0 ? content.Length : newline + 1;
            string line = content.Substring(pos, end - pos);

            if (previousLineBlank && line.StartsWith("From ", StringComparison.Ordinal) && current.Length > 0)
            {
                chunks.Add(current.ToString());
                current.Clear();
            }

            current.Append(line);
            previousLineBlank = line.Trim('\r', '\n').Length == 0;
            pos = end;
        }

        if (current.Length > 0)
        {
            chunks.Add(current.ToString());
        }

        return chunks;
    }

    /// <summary>
    /// Parses a raw chunk (dropping the "From " separator line) into a <see cref="MimeMessage"/>.
    /// </summary>
    /// <param name="chunk">The raw message chunk.</param>
    /// <returns>The parsed message.</returns>
    public static MimeMessage ParseChunk(string chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);

        string body = chunk;
        if (body.StartsWith("From ", StringComparison.Ordinal))
        {
            int firstNewline = body.IndexOf('\n');
            body = firstNewline < 0 ? string.Empty : body.Substring(firstNewline + 1);
        }

        using var memory = new MemoryStream(RawEncoding.GetBytes(body));
        return MimeMessage.Load(memory);
    }

    /// <summary>
    /// Overwrites the spool in place (keeping inode, owner and permissions) with the given chunks.
    /// </summary>
    /// <param name="path">The mbox file path.</param>
    /// <param name="chunks">The chunks to write.</param>
    public static void WriteChunks(string path, IReadOnlyList<string> chunks)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(chunks);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
        stream.SetLength(0);
        foreach (string chunk in chunks)
        {
            byte[] bytes = RawEncoding.GetBytes(chunk);
            stream.Write(bytes, 0, bytes.Length);
        }
    }

    /// <summary>
    /// Appends raw chunks to an archive mbox file, creating it (and its directory) if necessary.
    /// </summary>
    /// <param name="archivePath">The archive file path.</param>
    /// <param name="chunk">The raw chunk to append.</param>
    public static void AppendChunk(string archivePath, string chunk)
    {
        ArgumentNullException.ThrowIfNull(archivePath);
        ArgumentNullException.ThrowIfNull(chunk);

        string? directory = Path.GetDirectoryName(archivePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string text = chunk.EndsWith('\n') ? chunk : chunk + "\n";
        if (!text.EndsWith("\n\n", StringComparison.Ordinal))
        {
            text += "\n";
        }

        using var stream = new FileStream(archivePath, FileMode.Append, FileAccess.Write, FileShare.Read);
        byte[] bytes = RawEncoding.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    /// <summary>
    /// Returns the chunk with its Status header replaced by the given value (e.g. "RO" for read).
    /// </summary>
    /// <param name="chunk">The raw message chunk.</param>
    /// <param name="status">The new Status value.</param>
    /// <returns>The updated chunk.</returns>
    public static string SetStatus(string chunk, string status)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        ArgumentNullException.ThrowIfNull(status);

        var sb = new StringBuilder(chunk.Length + 16);
        int pos = 0;
        bool inserted = false;
        bool first = true;

        while (pos < chunk.Length)
        {
            int newline = chunk.IndexOf('\n', pos);
            int end = newline < 0 ? chunk.Length : newline + 1;
            string line = chunk.Substring(pos, end - pos);
            pos = end;

            if (first && line.StartsWith("From ", StringComparison.Ordinal))
            {
                sb.Append(line);
                first = false;
                continue;
            }

            first = false;

            if (!inserted)
            {
                if (line.Trim('\r', '\n').Length == 0)
                {
                    sb.Append("Status: ").Append(status).Append('\n');
                    inserted = true;
                }
                else if (line.StartsWith("Status:", StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append("Status: ").Append(status).Append('\n');
                    inserted = true;
                    continue;
                }
            }

            sb.Append(line);
        }

        return sb.ToString();
    }
}
