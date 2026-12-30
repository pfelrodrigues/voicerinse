namespace VoiceRinse.Tests;

public sealed class DeviceTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("voicerinse-device-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void SelectsDirectMLOnlyForCompatibleModelsOnWindows()
    {
        Assert.Equal(Device.Auto, RestorationOptions.SelectDevice(Device.Auto, Sidon.Model, true));
        Assert.Equal(Device.Cpu, RestorationOptions.SelectDevice(Device.Auto, Sidon.Model, false));
        Assert.Equal(Device.Cpu, RestorationOptions.SelectDevice(Device.Auto, VoiceFixer.Model, true));
        Assert.Equal(Device.DirectMl, RestorationOptions.SelectDevice(Device.DirectMl, Sidon.Model, true));
        Assert.Throws<ArgumentException>(() => RestorationOptions.SelectDevice(Device.DirectMl, Sidon.Model, false));
        Assert.Throws<ArgumentException>(() => Options.Parse(["lesson", "--device", "directml", "--model", "voicefixer"]));
        Assert.Equal(Device.Cpu, Options.Parse(["lesson", "--device", "CPU"]).Audio.Device);
        Assert.Equal(Options.Parse(["lesson"]).Audio.Device, Options.Parse(["lesson", "--device", "auto"]).Audio.Device);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestartsTheWholeItemOnceAndKeepsCpuForTheQueue(bool failsOnOpen)
    {
        int gpuCalls = 0, cpuCalls = 0;
        var gpu = new Adapter(fail: true);
        using var session = Create(Device.Auto, () =>
        {
            gpuCalls++;
            if (failsOnOpen)
                throw new EntryPointNotFoundException();
            return gpu;
        }, () =>
        {
            cpuCalls++;
            return new Adapter();
        });

        await RestoreAsync(session);
        await RestoreAsync(session);

        Assert.Equal(1, gpuCalls);
        Assert.Equal(1, cpuCalls);
        Assert.Equal(!failsOnOpen, gpu.Disposed);
    }

    [Fact]
    public async Task DoesNotSwitchDevicesWhenDirectMlIsRequired()
    {
        using var session = Create(Device.DirectMl, () => new Adapter(fail: true), () => new Adapter());
        await Assert.ThrowsAsync<DllNotFoundException>(() => RestoreAsync(session));
    }

    [Fact]
    public async Task RespectsExplicitCpuAndPrefersGpuByDefault()
    {
        using var cpu = Create(Device.Cpu, () => throw new InvalidOperationException(), () => new Adapter());
        using var gpu = Create(Device.Auto, () => new Adapter(), () => throw new InvalidOperationException());
        await RestoreAsync(cpu);
        await RestoreAsync(gpu);
    }

    [Fact]
    public async Task DoesNotRetryFileErrorsOrCancellation()
    {
        using var io = Create(Device.Auto, () => throw new IOException(), () => new Adapter());
        using var cancel = Create(Device.Auto, () => throw new OperationCanceledException(), () => new Adapter());
        await Assert.ThrowsAsync<IOException>(() => RestoreAsync(io));
        await Assert.ThrowsAsync<OperationCanceledException>(() => RestoreAsync(cancel));
    }

    [Fact]
    public async Task RejectsConcurrentUseAndKeepsTheSessionUsable()
    {
        using var session = Create(Device.Cpu, () => new Adapter(), () => new Adapter());
        using var input = new MemoryStream(new byte[4]);
        using var output = new MemoryStream();
        Task? concurrent = null;
        await session.RestoreAsync(input, output, _ =>
        {
            concurrent = session.RestoreAsync(input, output);
            Assert.Throws<InvalidOperationException>(session.Dispose);
        });
        Assert.NotNull(concurrent);
        await Assert.ThrowsAsync<InvalidOperationException>(() => concurrent);
        Assert.True(input.CanRead);
        Assert.True(output.CanWrite);
        await RestoreAsync(session);
    }

    private RestorationSession Create(Device device, Func<IRestorer> gpu, Func<IRestorer> cpu)
    {
        var model = Sidon.Model with { Files = [], Open = (_, _) => cpu(), OpenDirectMl = (_, _) => gpu() };
        var options = new RestorationOptions(modelDirectory: _folder.FullName);
        return new RestorationSession(options with { Model = model, Device = device });
    }

    private static async Task RestoreAsync(RestorationSession session)
    {
        byte[] original = [1, 2, 3, 4];
        using var input = new MemoryStream(original);
        using var output = new MemoryStream();
        await session.RestoreAsync(input, output);
        Assert.Equal(original, output.ToArray());
    }

    private sealed class Adapter(bool fail = false) : IRestorer
    {
        public bool Disposed { get; private set; }

        public void Restore(Stream input, Stream output, Action<int> progress, CancellationToken token)
        {
            input.CopyTo(output);
            progress(100);
            if (fail)
            {
                output.WriteByte(0);
                throw new DllNotFoundException();
            }
        }

        public void Dispose() => Disposed = true;
    }
}
