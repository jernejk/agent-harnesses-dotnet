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
    public void Punctuated_or_bold_approve_on_the_first_line_approves(string text)
    {
        Assert.True(ReviewVerdict.IsApprove(text));
        Assert.Equal("approve", ReviewVerdict.Decide(text));
    }

    [Theory]
    [InlineData("APPROVED")]
    [InlineData("Approve with changes")]
    [InlineData("I approve")]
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
}
