using Meldii;
using Xunit;

namespace Meldii.Tests
{
    public class GithubPageUrlTests
    {
        [Theory]
        [InlineData("https://github.com/MadBuffoon/InfoBucket", "https://github.com/MadBuffoon/InfoBucket")]
        [InlineData("https://github.com/MadBuffoon/InfoBucket/", "https://github.com/MadBuffoon/InfoBucket")]
        [InlineData("https://github.com/MadBuffoon/InfoBucket/releases", "https://github.com/MadBuffoon/InfoBucket/releases")]
        [InlineData("https://github.com/MadBuffoon/InfoBucket/releases/latest", "https://github.com/MadBuffoon/InfoBucket/releases/latest")]
        [InlineData("http://github.com/MadBuffoon/InfoBucket", "https://github.com/MadBuffoon/InfoBucket")]
        [InlineData("http://github.com/MadBuffoon/InfoBucket/releases", "https://github.com/MadBuffoon/InfoBucket/releases")]
        [InlineData("https://www.github.com/MadBuffoon/InfoBucket", "https://github.com/MadBuffoon/InfoBucket")]
        public void Resolve_uses_github_url_field(string url, string expected)
        {
            Assert.Equal(expected, GithubPageUrl.Resolve(url, null));
        }

        [Theory]
        [InlineData("https://github.com/MadBuffoon/InfoBucket")]
        [InlineData("https://github.com/MadBuffoon/InfoBucket/releases")]
        [InlineData("https://github.com/MadBuffoon/InfoBucket/releases/latest")]
        [InlineData("http://github.com/MadBuffoon/InfoBucket")]
        [InlineData("https://api.github.com/repos/MadBuffoon/InfoBucket/releases/latest")]
        [InlineData("https://api.github.com/repos/MadBuffoon/InfoBucket")]
        public void Resolve_derives_repo_page_from_updateurl_when_url_is_missing(string updateUrl)
        {
            Assert.Equal("https://github.com/MadBuffoon/InfoBucket", GithubPageUrl.Resolve(null, updateUrl));
            Assert.Equal("https://github.com/MadBuffoon/InfoBucket", GithubPageUrl.Resolve("", updateUrl));
        }

        [Fact]
        public void Resolve_derives_repo_page_from_updateurl_when_url_is_not_github()
        {
            Assert.Equal(
                "https://github.com/MadBuffoon/InfoBucket",
                GithubPageUrl.Resolve("https://forums.example.com/addon", "https://github.com/MadBuffoon/InfoBucket/releases"));
            Assert.Equal(
                "https://github.com/MadBuffoon/InfoBucket",
                GithubPageUrl.Resolve("https://example.com/addon", "https://api.github.com/repos/MadBuffoon/InfoBucket/releases/latest"));
        }

        [Fact]
        public void Resolve_prefers_url_over_updateurl()
        {
            Assert.Equal(
                "https://github.com/MadBuffoon/InfoBucket/releases",
                GithubPageUrl.Resolve(
                    "https://github.com/MadBuffoon/InfoBucket/releases",
                    "https://github.com/OtherOwner/OtherRepo"));
            Assert.Equal(
                "https://github.com/MadBuffoon/InfoBucket",
                GithubPageUrl.Resolve(
                    "http://github.com/MadBuffoon/InfoBucket",
                    "https://api.github.com/repos/OtherOwner/OtherRepo/releases/latest"));
        }

        [Theory]
        [InlineData("  https://github.com/MadBuffoon/InfoBucket.git  ", "https://github.com/MadBuffoon/InfoBucket")]
        [InlineData("https://GitHub.com/MadBuffoon/InfoBucket.GIT", "https://github.com/MadBuffoon/InfoBucket")]
        [InlineData("HTTPS://GITHUB.COM/MadBuffoon/InfoBucket", "https://github.com/MadBuffoon/InfoBucket")]
        [InlineData("https://github.com/MadBuffoon/InfoBucket.git/releases", "https://github.com/MadBuffoon/InfoBucket/releases")]
        public void Resolve_trims_whitespace_git_suffix_and_host_casing(string url, string expected)
        {
            Assert.Equal(expected, GithubPageUrl.Resolve(url, null));
        }

        [Theory]
        [InlineData("  https://github.com/MadBuffoon/InfoBucket.git/  ")]
        [InlineData("https://API.GITHUB.COM/repos/MadBuffoon/InfoBucket.git/releases/latest")]
        public void Resolve_normalizes_updateurl_whitespace_git_suffix_and_casing(string updateUrl)
        {
            Assert.Equal("https://github.com/MadBuffoon/InfoBucket", GithubPageUrl.Resolve("https://example.com", updateUrl));
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("", "")]
        [InlineData("   ", "  ")]
        [InlineData("https://forums.firefallthegame.com/community/threads/addon", null)]
        [InlineData("https://example.com/addon", "https://example.com/updates")]
        [InlineData("not a url", "also not a url")]
        [InlineData("javascript:alert(1)", null)]
        [InlineData("file:///C:/addons/info.ini", "file:///tmp/repo")]
        [InlineData("ftp://github.com/MadBuffoon/InfoBucket", null)]
        [InlineData("https://github.com/MadBuffoon", null)]
        [InlineData("https://gist.github.com/MadBuffoon/abc", null)]
        [InlineData("https://gitlab.com/MadBuffoon/InfoBucket", null)]
        [InlineData(null, "javascript:alert(1)")]
        [InlineData("", "file://github.com/MadBuffoon/InfoBucket")]
        public void Resolve_returns_null_for_missing_or_non_github_links(string url, string updateUrl)
        {
            Assert.Null(GithubPageUrl.Resolve(url, updateUrl));
        }

        [Fact]
        public void Resolve_converts_api_url_field_to_the_repo_page()
        {
            Assert.Equal(
                "https://github.com/MadBuffoon/InfoBucket",
                GithubPageUrl.Resolve("https://api.github.com/repos/MadBuffoon/InfoBucket/releases/latest", null));
        }
    }
}
