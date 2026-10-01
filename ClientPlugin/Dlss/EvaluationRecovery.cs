namespace ClientPlugin.Dlss;

/// <summary>Yield failed frames; stop after three consecutive failures until settings change.</summary>
internal sealed class EvaluationRecovery
{
    internal int ConsecutiveFailures { get; private set; }
    internal bool BypassThisFrame { get; private set; }
    internal bool Stopped => ConsecutiveFailures >= 3;

    internal void BeginFrame() => BypassThisFrame = false;

    internal void FailFrame(bool fatal = false)
    {
        if (!BypassThisFrame)
            ConsecutiveFailures++;
        if (fatal)
            ConsecutiveFailures = 3;
        BypassThisFrame = true;
    }

    internal void Succeed() => ConsecutiveFailures = 0;

    internal void Reset()
    {
        ConsecutiveFailures = 0;
        BypassThisFrame = false;
    }
}
