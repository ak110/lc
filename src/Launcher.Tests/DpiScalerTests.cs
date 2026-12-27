using FluentAssertions;
using Launcher.Core;
using Xunit;

namespace Launcher.Tests;

public sealed class DpiScalerTests
{
    [Theory]
    [InlineData(96, 400, 350, 400, 350)]
    [InlineData(120, 400, 350, 500, 438)]
    [InlineData(144, 400, 350, 600, 525)]
    [InlineData(192, 400, 350, 800, 700)]
    public void 論理サイズとデバイスサイズを両方向へ換算する(int dpi, int logicalW, int logicalH, int deviceW, int deviceH)
    {
        var logical = new Size(logicalW, logicalH);
        var device = new Size(deviceW, deviceH);

        DpiScaler.ToDevice(logical, dpi).Should().Be(device);
        DpiScaler.ToLogical(device, dpi).Should().Be(logical);
    }

    [Theory]
    [InlineData(96, 200, 125, 200, 125)]
    [InlineData(120, 200, 125, 250, 156)]
    [InlineData(144, 200, 125, 300, 188)]
    [InlineData(192, 200, 125, 400, 250)]
    public void 論理位置とデバイス位置を両方向へ換算する(int dpi, int logicalX, int logicalY, int deviceX, int deviceY)
    {
        var logical = new Point(logicalX, logicalY);
        var device = new Point(deviceX, deviceY);

        DpiScaler.ToDevice(logical, dpi).Should().Be(device);
        DpiScaler.ToLogical(device, dpi).Should().Be(logical);
    }

    [Fact]
    public void ある倍率で保存したサイズを別の倍率で開いても同じ見た目の大きさになる()
    {
        var savedAt125 = DpiScaler.ToLogical(new Size(500, 438), 120);
        var openedAt150 = DpiScaler.ToDevice(savedAt125, 144);
        var openedAt200 = DpiScaler.ToDevice(savedAt125, 192);

        openedAt150.Should().Be(new Size(600, 525));
        openedAt200.Should().Be(new Size(800, 700));
    }

    [Fact]
    public void 不正なDPIは等倍として扱う()
    {
        DpiScaler.ToDevice(new Size(400, 350), 0).Should().Be(new Size(400, 350));
        DpiScaler.ToLogical(new Size(400, 350), -96).Should().Be(new Size(400, 350));
    }
}
