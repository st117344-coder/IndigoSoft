namespace MarketPulse.Application.Stats;

public sealed class PulseCounters
{
    private long inbound;
    private long parsed;
    private long dupes;
    private long saved;
    private long tossed;
    private long pgFails;
    private int held;
    private int queueDepth;

    public long Inbound => Interlocked.Read(ref inbound);
    public long Parsed => Interlocked.Read(ref parsed);
    public long Dupes => Interlocked.Read(ref dupes);
    public long Saved => Interlocked.Read(ref saved);
    public long Tossed => Interlocked.Read(ref tossed);
    public long PgFails => Interlocked.Read(ref pgFails);
    public int Held => Volatile.Read(ref held);
    public int QueueDepth => Volatile.Read(ref queueDepth);

    public void MarkInbound() => Interlocked.Increment(ref inbound);
    public void MarkParsed() => Interlocked.Increment(ref parsed);
    public void MarkDupe() => Interlocked.Increment(ref dupes);
    public void MarkSaved(int count) => Interlocked.Add(ref saved, count);
    public void MarkTossed(int count) => Interlocked.Add(ref tossed, count);
    public void MarkPgFail() => Interlocked.Increment(ref pgFails);

    public void SetHeld(int value) => Volatile.Write(ref held, value);
    public void SetQueueDepth(int value) => Volatile.Write(ref queueDepth, value);

    public string Line() =>
        $"in={Inbound} parsed={Parsed} dupes={Dupes} saved={Saved} tossed={Tossed} pgFail={PgFails} held={Held} queue={QueueDepth}";
}
