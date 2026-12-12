using Xunit;

namespace Boxing.Core.Tests;

public class ContactBannerLabelTests
{
    [Theory]
    [InlineData(ContactKind.Jab, "Contact", "Contact: Jab")]
    [InlineData(ContactKind.LeadHook, "Blocked", "Blocked: Lead Hook")]
    [InlineData(ContactKind.Cross, "Blocked", "Blocked: Cross")]
    public void ShowUsesTheLabelAndThePunchName(ContactKind kind, string label, string expected)
    {
        var banner = new ContactBanner(3);
        banner.Show(kind, label);
        Assert.Equal(expected, banner.Text);
    }

    [Fact]
    public void NoneShowsNothing()
    {
        var banner = new ContactBanner(3);
        banner.Show(ContactKind.None, "Blocked");
        Assert.False(banner.IsVisible);
    }
}
