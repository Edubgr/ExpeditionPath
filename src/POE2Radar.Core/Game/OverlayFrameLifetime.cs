namespace POE2Radar.Core.Game;

/// <summary>A failed read can retain a recently painted frame, but never renew its lifetime.</summary>
public sealed class OverlayFrameLifetime
{
    readonly long graceMs;
    long? lastFrame;
    public OverlayFrameLifetime(long graceMs = 500) => this.graceMs = graceMs;
    public void Confirm(long now) => lastFrame = now;
    public bool CanRetain(long now) => lastFrame is { } frame && now >= frame && now - frame <= graceMs;
    public void Reset() => lastFrame = null;
}
