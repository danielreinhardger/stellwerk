using System.Runtime.InteropServices;

namespace Stellwerk.Core.Pc;

/// <param name="IsShort">It only has 32 bits, so it starts again at zero now and then.</param>
readonly record struct Count(long Value, bool IsShort)
{
    /// <summary>Null when it was reset.</summary>
    public long? Since(Count earlier) =>
        IsShort ? (uint)(Value - earlier.Value) : Value >= earlier.Value ? Value - earlier.Value : null;
}

/// <summary>All counters of a set at one moment, by their number.</summary>
/// <param name="Time">In steps of 100 nanoseconds.</param>
sealed record CounterReading(long Time, IReadOnlyDictionary<int, Count> Counts)
{
    /// <summary>The share of the time since an earlier reading that this counter ran, 0 to 1. Null when Windows does not have it.</summary>
    public double? ShareSince(CounterReading earlier, int counter) =>
        Growth(earlier, counter) is { } ran && Time > earlier.Time ? (double)ran / (Time - earlier.Time) : null;

    /// <summary>The average since an earlier reading, for counters that come with a second one that says how much was counted.</summary>
    public double? AverageSince(CounterReading earlier, int counter, int counted) =>
        Growth(earlier, counter) is { } sum && Growth(earlier, counted) is > 0 and var number ? (double)sum / number : null;

    long? Growth(CounterReading earlier, int counter) =>
        Counts.TryGetValue(counter, out var now) && earlier.Counts.TryGetValue(counter, out var before) ? now.Since(before) : null;
}

/// <summary>
/// Reads one set of Windows' performance counters by its id. PDH, the usual way, finds counters by their name, and for that it keeps the
/// names of all counters on this PC in memory, about 3.6 MB.
/// </summary>
/// <param name="set">As Windows lists it under "Perflib\_V2Providers" in the registry. The same on every PC.</param>
/// <param name="instance">What is counted, such as "_Total".</param>
sealed unsafe class CounterSet(Guid set, string instance) : IDisposable
{
    const uint AllCounters = uint.MaxValue, AnyNumber = uint.MaxValue;
    const int SeveralCounters = 2, NotEnoughMemory = 8;
    const int Alignment = 8;

    readonly nint _query = Open(set, instance);
    byte[] _answer = new byte[2048];

    /// <summary>Null when this Windows does not have the set, or nothing of that name.</summary>
    public CounterReading? Read()
    {
        if (_query == 0) return null;
        while (true)
        {
            int result, needed;
            fixed (byte* answer = _answer) result = PerfQueryCounterData(_query, answer, _answer.Length, out needed);
            if (result != NotEnoughMemory) return result == 0 ? Parse(_answer.AsSpan(0, needed)) : null;
            _answer = new byte[needed];
        }
    }

    /// <summary>Some sets find an instance by its name alone. Others also want its number, which is 0 for the first of that name.</summary>
    static nint Open(Guid set, string instance) => Open(set, instance, AnyNumber) is not 0 and var query ? query : Open(set, instance, 0);

    /// <summary>What Windows did not find stays in the query as an error, so each try gets its own.</summary>
    static nint Open(Guid set, string instance, uint number)
    {
        if (PerfOpenQueryHandle(null, out var query) != 0) return 0;
        var bytes = (sizeof(Wanted) + (instance.Length + 1) * sizeof(char) + Alignment - 1) / Alignment * Alignment;
        var buffer = stackalloc byte[bytes];
        new Span<byte>(buffer, bytes).Clear();
        var wanted = (Wanted*)buffer;
        *wanted = new() { Set = set, Size = bytes, Counter = AllCounters, Instance = number };
        instance.CopyTo(new Span<char>(wanted + 1, instance.Length));
        if (PerfAddCounters(query, buffer, bytes) == 0 && wanted->Status == 0) return query;
        _ = PerfCloseQueryHandle(query);
        return 0;
    }

    /// <summary>
    /// An answer is a header, how many counters there are, their numbers, and then their values, each with its length. Newer versions of
    /// Windows may add to any of that, so every length is taken from the answer. Null when it does not add up.
    /// </summary>
    internal static CounterReading? Parse(ReadOnlySpan<byte> answer)
    {
        try { return TakeApart(answer); }
        catch (ArgumentException) { return null; }      // it ends too early
    }

    static CounterReading? TakeApart(ReadOnlySpan<byte> answer)
    {
        var header = MemoryMarshal.Read<Header>(answer);
        var rest = answer[sizeof(Header)..];
        var result = MemoryMarshal.Read<Result>(rest);
        if (header.Results != 1 || result.Status != 0 || result.Kind != SeveralCounters) return null;

        rest = rest[sizeof(Result)..];
        var numbers = MemoryMarshal.Read<Numbers>(rest);
        var ids = MemoryMarshal.Cast<byte, int>(rest[sizeof(Numbers)..numbers.Size]);
        rest = rest[numbers.Size..];
        var counts = new Dictionary<int, Count>(numbers.Count);
        foreach (var id in ids[..numbers.Count])
        {
            var value = MemoryMarshal.Read<Value>(rest);
            var content = rest.Slice(sizeof(Value), value.Bytes);
            if (value.Bytes == sizeof(long)) counts[id] = new(MemoryMarshal.Read<long>(content), IsShort: false);
            else if (value.Bytes == sizeof(uint)) counts[id] = new(MemoryMarshal.Read<uint>(content), IsShort: true);
            rest = rest[value.Size..];
        }
        return new(header.Time, counts);
    }

    public void Dispose()
    {
        if (_query != 0) _ = PerfCloseQueryHandle(_query);
    }

    /// <summary>PERF_COUNTER_IDENTIFIER. The name of the instance follows.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Wanted
    {
        [FieldOffset(0)] public Guid Set;
        [FieldOffset(16)] public int Status;
        [FieldOffset(20)] public int Size;
        [FieldOffset(24)] public uint Counter;
        [FieldOffset(28)] public uint Instance;
    }

    /// <summary>PERF_DATA_HEADER.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 48)]
    struct Header
    {
        [FieldOffset(4)] public int Results;
        [FieldOffset(16)] public long Time;
    }

    /// <summary>PERF_COUNTER_HEADER.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    struct Result
    {
        [FieldOffset(0)] public int Status;
        [FieldOffset(4)] public int Kind;
    }

    /// <summary>PERF_MULTI_COUNTERS. The numbers follow.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    struct Numbers
    {
        [FieldOffset(0)] public int Size;
        [FieldOffset(4)] public int Count;
    }

    /// <summary>PERF_COUNTER_DATA. The value follows, and room up to the next multiple of 8.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    struct Value
    {
        [FieldOffset(0)] public int Bytes;
        [FieldOffset(4)] public int Size;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int PerfOpenQueryHandle(string? machine, out nint query);
    [DllImport("advapi32.dll")] static extern int PerfAddCounters(nint query, byte* wanted, int bytes);
    [DllImport("advapi32.dll")] static extern int PerfQueryCounterData(nint query, byte* answer, int bytes, out int needed);
    [DllImport("advapi32.dll")] static extern int PerfCloseQueryHandle(nint query);
}
