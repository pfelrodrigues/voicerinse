namespace VoiceRinse.Tests;

public sealed class RestorationSessionTests
{
    [Fact]
    public void ExposesTheModelsAndTheirInputAndOutputRates()
    {
        var defaults = new RestorationOptions();
        var alternative = new RestorationOptions("VoiceFixer", threads: 2);
        Assert.Contains(RestorationOptions.DefaultModel, RestorationOptions.AvailableModels);
        Assert.Equal(RestorationOptions.DefaultModel, defaults.ModelId);
        Assert.Equal((16000, 48000), (defaults.InputRate, defaults.OutputRate));
        Assert.Equal("voicefixer", alternative.ModelId);
        Assert.Equal((44100, 44100), (alternative.InputRate, alternative.OutputRate));
        Assert.Equal(Device.Cpu, alternative.Device);
        Assert.Equal(2, alternative.Threads);
    }

    [Fact]
    public void RejectsInvalidConfiguration()
    {
        Assert.Throws<ArgumentException>(() => new RestorationOptions("unknown"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RestorationOptions(threads: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RestorationOptions(threads: 257));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RestorationOptions(device: (Device)100));
    }

    [Fact]
    public async Task RejectsInvalidStreamsBeforePreparingWeights()
    {
        var directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        using var session = new RestorationSession(new RestorationOptions(modelDirectory: directory));
        using var input = new MemoryStream(new byte[4]);
        using var empty = new MemoryStream();
        using var output = new MemoryStream();
        using var partial = new MemoryStream(new byte[3]);
        using var readOnly = new MemoryStream([], writable: false);
        using var existing = new MemoryStream([1, 2, 3]);
        using var pipe = new NonSeekableStream();
        await Assert.ThrowsAsync<InvalidDataException>(() => session.RestoreAsync(empty, output));
        await Assert.ThrowsAsync<InvalidDataException>(() => session.RestoreAsync(partial, empty));
        await Assert.ThrowsAsync<ArgumentException>(() => session.RestoreAsync(input, input));
        await Assert.ThrowsAsync<ArgumentException>(() => session.RestoreAsync(input, readOnly));
        await Assert.ThrowsAsync<ArgumentException>(() => session.RestoreAsync(input, existing));
        await Assert.ThrowsAsync<ArgumentException>(() => session.RestoreAsync(input, pipe));
        await Assert.ThrowsAsync<ArgumentException>(() => session.RestoreAsync(pipe, empty));
        Assert.Equal(new byte[] { 1, 2, 3 }, existing.ToArray());
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task HonorsCancellationAndDisposalBeforeLoadingTheModel()
    {
        var directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var session = new RestorationSession(new RestorationOptions(modelDirectory: directory));
        using var input = new MemoryStream(new byte[4]);
        using var output = new MemoryStream();
        var token = new CancellationToken(canceled: true);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => session.RestoreAsync(input, output, cancellationToken: token));
        Assert.Equal(token, error.CancellationToken);
        session.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.RestoreAsync(input, output));
        Assert.False(Directory.Exists(directory));
        Assert.True(input.CanRead);
        Assert.True(output.CanWrite);
    }

    private sealed class NonSeekableStream : MemoryStream
    {
        public override bool CanSeek => false;
    }
}
