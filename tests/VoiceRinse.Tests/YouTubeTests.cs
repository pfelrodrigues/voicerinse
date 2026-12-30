namespace VoiceRinse.Tests;

public class YouTubeTests
{
    private const string Watch = "https://www.youtube.com/watch?v=demo_videoA";
    private const string ListId = "PL_Example-0123456789_ABCDEFGHIJKL";

    [Fact]
    public void WatchLinkWithListSelectsEntirePlaylistUnlessSingle()
    {
        var link = $"{Watch}&list={ListId}&index=1";

        Assert.Equal($"https://www.youtube.com/playlist?list={ListId}", YouTube.ResolveUrl(link, false));
        Assert.Equal(Watch, YouTube.ResolveUrl(link, true));
    }

    [Theory]
    [InlineData("https://youtu.be/demo_videoA?t=50")]
    [InlineData("https://m.youtube.com/watch?feature=share&v=demo_videoA")]
    [InlineData("https://youtube.com/shorts/demo_videoA")]
    [InlineData("https://youtube.com/embed/demo_videoA")]
    public void IsolatesTheVideoId(string link)
    {
        Assert.Equal(Watch, YouTube.ResolveUrl(link, false));
    }

    [Theory]
    [InlineData("--exec=invalid")]
    [InlineData("https://youtube.com.example.org/watch?v=demo_videoA")]
    [InlineData("https://youtube.com/watch?v=demo_videoA%26arg")]
    [InlineData("https://youtube.com/playlist?list=../file")]
    [InlineData("file:///etc/hosts")]
    public void RejectsUntrustedOrMalformedLinks(string link)
    {
        Assert.Throws<ArgumentException>(() => YouTube.ResolveUrl(link, false));
    }

    [Fact]
    public void SingleRequiresAVideo()
    {
        var link = $"https://www.youtube.com/playlist?list={ListId}";

        Assert.Equal(link, YouTube.ResolveUrl(link, false));
        Assert.Throws<ArgumentException>(() => YouTube.ResolveUrl(link, true));
    }

    [Fact]
    public void PreservesPlaylistPositionsEvenWhenSomeVideosAreUnavailable()
    {
        var videos = YouTube.ParseVideos("""
            {"id":"demo_videoA","title":"Introduction to audio","playlist_index":1}
            {"id":"demo_videoQ","playlist_index":3}
            """);

        Assert.Collection(videos,
            video => Assert.Equal(new Video("demo_videoA", "Introduction to audio", 1), video),
            video => Assert.Equal(new Video("demo_videoQ", "demo_videoQ", 3), video));
    }

    [Fact]
    public void SingleVideoHasPositionOne()
    {
        var video = Assert.Single(YouTube.ParseVideos("""{"id":"demo_videoA","title":"Lesson"}"""));
        Assert.Equal(new Video("demo_videoA", "Lesson", 1), video);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"id":"../example1"}""")]
    public void RefusesEmptyOrInvalidResults(string data)
    {
        Assert.Throws<InvalidDataException>(() => YouTube.ParseVideos(data));
    }
}
