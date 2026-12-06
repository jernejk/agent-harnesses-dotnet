/// How the frontier modes read a reviewer's answer and a fixer's reply. Pure text rules, kept apart
/// from Frontier.cs so the boundary tests can check them without a model.
static class ReviewVerdict
{
    // APPROVE alone (any case, markdown emphasis, a trailing "." "!" or ":"), or APPROVE followed by
    // ". " "! " ": " or a dash and then an explanation on the same line.
    static readonly System.Text.RegularExpressions.Regex Approval = new(
        """^[*_`"' ]*APPROVE[*_`"']*(?:[.!:]?[*_`"' ]*$|(?:[.!:]|\s[—–-])[*_`"']*\s+\S.*$)""",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// The first non-empty line approves: "APPROVE", "APPROVE.", "**Approve**", "APPROVE. The patch
    /// restores…". "APPROVED", "Approve with changes", "APPROVE, but…" and "I approve" are not approvals.
    public static bool IsApprove(string text) => Lines(text).FirstOrDefault() is { } first && Approval.IsMatch(first);

    /// What Sol sees when it re-reviews a round in which the fixer changed nothing: its own previous
    /// findings (each step is a new session) and the fixer's reply.
    public static string ReReviewNote(string findings, string reply) => $"""
        ## Your previous findings

        {findings}

        ## The fixer's reply to those findings (it changed nothing this round)

        {reply}

        The fixer may be mistaken, and it may not answer every finding. Check its claims against the source
        and keep each finding that still holds.
        """;

    /// A review is "approve", "findings" (one to five "- " bullets, wrapped lines allowed) or
    /// "invalid_review".
    public static string Decide(string text)
    {
        if (IsApprove(text)) return "approve";
        var lines = Lines(text);
        // A line that doesn't start with "- " continues the previous bullet (wrapped findings).
        var bullets = lines.SkipWhile(l => !l.StartsWith("- ")).Count(l => l.StartsWith("- ") && l.Length > 2);
        return lines.Length > 0 && lines[0].StartsWith("- ") && bullets is >= 1 and <= 5
            ? "findings" : "invalid_review";
    }

    /// A fix step that wrote no proposal: "approved" (it says the patch already resolves the
    /// findings), "declined" (it answered but disputes or skips them) or "expected_one_proposal"
    /// (no answer at all).
    public static string WithoutProposal(string text) =>
        IsApprove(text) ? "approved" : Lines(text).Length > 0 ? "declined" : "expected_one_proposal";

    static string[] Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
