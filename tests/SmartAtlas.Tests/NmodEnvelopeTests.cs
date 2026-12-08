using Xunit;

namespace SmartAtlas.Tests;

public class NmodEnvelopeTests
{
    [Fact]
    public void Envelope_RoundTrips()
    {
        byte[] frame = NmodEnvelope.Encode("smartatlas", "PreviewRequest", "{\"preset\":1}", 42);
        Assert.True(NmodEnvelope.TryDecode(frame, out string channel, out string type, out string json));
        Assert.Equal("smartatlas", channel);
        Assert.Equal("PreviewRequest", type);
        Assert.Equal("{\"preset\":1}", json);
    }

    [Fact]
    public void Envelope_HeaderIsBigEndianNmod()
    {
        byte[] frame = NmodEnvelope.Encode("a", "b", "c", 1);
        Assert.Equal(new byte[] { 0x4E, 0x4D, 0x4F, 0x44, 0x00, 0x01, 0x00, 0x01, (byte)'a' }, frame[..9]);
        Assert.Equal(1, frame[^1]);
        Assert.Equal(4 + 2 + 2 + 1 + 2 + 1 + 4 + 1 + 8, frame.Length);
    }

    [Fact]
    public void Envelope_RejectsWrongMagic()
    {
        byte[] frame = NmodEnvelope.Encode("a", "b", "c", 1);
        frame[0] = 0;
        Assert.False(NmodEnvelope.TryDecode(frame, out _, out _, out _));
    }

    [Fact]
    public void Envelope_RejectsTruncatedFrames()
    {
        byte[] frame = NmodEnvelope.Encode("smartatlas", "ApplyRequest", "{}", 7);
        for (int len = 0; len < frame.Length; len++)
            Assert.False(NmodEnvelope.TryDecode(frame.AsSpan(0, len), out _, out _, out _));
    }

    [Fact]
    public void Envelope_RejectsHugeDeclaredPayload()
    {
        byte[] frame = NmodEnvelope.Encode("a", "b", "", 1);
        // payload length field sits after magic(4)+ver(2)+len(2)+a(1)+len(2)+b(1)
        frame[12] = 0xFF; frame[13] = 0xFF; frame[14] = 0xFF; frame[15] = 0xFF;
        Assert.False(NmodEnvelope.TryDecode(frame, out _, out _, out _));
    }
}
