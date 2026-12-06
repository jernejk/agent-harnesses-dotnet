public sealed class ReviewVerdictTests
{
    [Theory]
    [InlineData("APPROVE")]
    [InlineData("APPROVE.")]
    [InlineData("**APPROVE**")]
    [InlineData("**APPROVE.**")]
    [InlineData("`APPROVE`")]
    [InlineData("Approve!")]
    [InlineData("\n  APPROVE.\nThe guard covers null and unknown tiers.")]
    [InlineData("APPROVE. The existing patch restores the 1.4.1 rounding.")]
    [InlineData("**APPROVE** — the guard covers null tiers.")]
    public void Punctuated_or_bold_approve_on_the_first_line_approves(string text)
    {
        Assert.True(ReviewVerdict.IsApprove(text));
        Assert.Equal("approve", ReviewVerdict.Decide(text));
    }

    [Theory]
    [InlineData("APPROVED")]
    [InlineData("Approve with changes")]
    [InlineData("I approve")]
    [InlineData("APPROVE, but add a test")]
    [InlineData("APPROVE the null guard")]
    [InlineData("Looks good.\nAPPROVE")]
    [InlineData("")]
    public void Anything_else_is_not_an_approval(string text) =>
        Assert.False(ReviewVerdict.IsApprove(text));

    [Fact]
    public void Wrapped_bullets_are_findings()
    {
        var review = "- src/Pricing.cs:42: handle a null tier\n  because legacy customers have none\n- add a test";

        Assert.Equal("findings", ReviewVerdict.Decide(review));
    }

    [Fact]
    public void Prose_or_six_bullets_are_an_invalid_review()
    {
        Assert.Equal("invalid_review", ReviewVerdict.Decide("The patch is mostly fine."));
        Assert.Equal("invalid_review", ReviewVerdict.Decide(string.Join('\n', Enumerable.Repeat("- x", 6))));
    }

    [Theory]
    [InlineData("APPROVE.", "approved")]
    [InlineData("The null tier can't reach this code, so no change is needed.", "declined")]
    [InlineData("  \n ", "expected_one_proposal")]
    public void A_fix_step_without_a_proposal_is_classified(string reply, string expected) =>
        Assert.Equal(expected, ReviewVerdict.WithoutProposal(reply));

    [Fact]
    public void A_re_review_after_an_applied_fix_shows_the_previous_findings()
    {
        var findings = "- Receipt.cs:18: parse the flag as a string, not bool?";

        var note = ReviewVerdict.ReReviewAfterFix(findings);

        Assert.Contains(findings, note);
        Assert.Contains("If the patch is mergeable, answer with exactly APPROVE.", note);
    }

    [Fact]
    public void A_re_review_after_a_decline_keeps_every_previous_finding()
    {
        var findings = "- Pricing.cs:42: handle a null tier\n- add a regression test for unknown tiers";
        var reply = "The null tier can't reach this code, so no change is needed.";

        var note = ReviewVerdict.ReReviewNote(findings, reply);

        Assert.Contains("handle a null tier", note);
        Assert.Contains("add a regression test for unknown tiers", note);
        Assert.Contains(reply, note);
    }
}
