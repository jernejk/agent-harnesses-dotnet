/// How the frontier modes read a reviewer's answer and a fixer's reply. Pure text rules, kept apart
/// from Frontier.cs so the boundary tests can check them without a model.
static class ReviewVerdict
{
    static readonly char[] Decoration = ['*', '_', '`', '"', '\'', ' '];

    /// The first non-empty line says APPROVE. Case, markdown emphasis and a trailing "." "!" or ":"
    /// don't matter ("APPROVE.", "**Approve**"); an explanation may follow on later lines.
    /// "APPROVED", "Approve with changes" and "I approve" are not approvals.
    public static bool IsApprove(string text)
    {
        var first = Lines(text).FirstOrDefault();
        if (first is null) return false;
        var word = first.Trim(Decoration).TrimEnd('.', '!', ':').Trim(Decoration);
        return word.Equals("APPROVE", StringComparison.OrdinalIgnoreCase);
    }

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
