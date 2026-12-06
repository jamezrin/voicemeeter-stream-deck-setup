
using System;

internal sealed class DuckEnvelope
{
    private readonly double thresholdIn, thresholdOut, attackMs, holdMs, releaseMs, depthDb;
    private double lastVoiceMs, startMs, startDb, targetDb, durationMs;
    private bool initialized, speaking;

    internal DuckEnvelope(double thresholdIn, double thresholdOut, double attackMs,
                          double holdMs, double releaseMs, double depthDb)
    {
        this.thresholdIn = thresholdIn;
        this.thresholdOut = thresholdOut;
        this.attackMs = attackMs;
        this.holdMs = holdMs;
        this.releaseMs = releaseMs;
        this.depthDb = depthDb;
    }

    internal double Step(double nowMs, double normalDb, bool broadcast, bool enabled,
                         bool muted, double microphoneDb)
    {
        if (!initialized || !broadcast || !enabled)
        {
            initialized = true;
            speaking = false;
            startDb = targetDb = normalDb;
            durationMs = 0;
            if (!broadcast || !enabled)
                return normalDb;
        }

        if (muted)
            speaking = false;
        else if (microphoneDb >= (speaking ? thresholdOut : thresholdIn))
        {
            speaking = true;
            lastVoiceMs = nowMs;
        }
        else if (speaking && nowMs - lastVoiceMs >= holdMs)
            speaking = false;

        double current = durationMs == 0 ? targetDb :
            startDb + (targetDb - startDb) * Math.Min(1, (nowMs - startMs) / durationMs);
        double next = speaking ? Math.Max(-60, normalDb - depthDb) : normalDb;
        if (next != targetDb)
        {
            startDb = current;
            startMs = nowMs;
            durationMs = next < current ? attackMs : releaseMs;
            targetDb = next;
        }
        return current;
    }
}
