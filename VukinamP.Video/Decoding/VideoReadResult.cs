using VukinamP.Video.Frames;

namespace VukinamP.Video.Decoding;

/// <summary>Rezultat <see cref="IVideoFrameSource.ReadFrame"/>.</summary>
/// <param name="Status">Šta se desilo.</param>
/// <param name="Frame">Kopirana slika kad je <see cref="VideoReadStatus.Frame"/>; inače null.</param>
/// <param name="Start">Početak pročitane slike na vremenskoj osi (i kod preskočene); kod kraja videa nula.</param>
/// <param name="End">Kraj pročitane slike (i kod preskočene); kod kraja videa nula.</param>
public readonly record struct VideoReadResult(VideoReadStatus Status, VideoFrame? Frame, TimeSpan Start, TimeSpan End)
{
    public static VideoReadResult EndOfStream { get; } = new(VideoReadStatus.EndOfStream, null, TimeSpan.Zero, TimeSpan.Zero);

    public static VideoReadResult FromFrame(VideoFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return new VideoReadResult(VideoReadStatus.Frame, frame, frame.Timestamp, frame.End);
    }

    public static VideoReadResult Skipped(TimeSpan start, TimeSpan end) => new(VideoReadStatus.Skipped, null, start, end);
}
