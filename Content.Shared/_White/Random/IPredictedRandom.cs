namespace Content.Shared._White.Random;

/// <summary>
/// Creates deterministic generators from the current game tick, optionally combined with
/// a network entity ID. An explicit seed is independent of the tick.
/// </summary>
/// <remarks>
/// Each call starts a new sequence. Keep the generator returned by GetRandom()
/// to draw multiple values in the same tick.
/// </remarks>
public interface IPredictedRandom
{
    /// <summary>
    /// Get the underlying <see cref="Xoroshiro64S"/>.
    /// </summary>
    Xoroshiro64S GetRandom();

    /// <inheritdoc cref="GetRandom()"/>
    Xoroshiro64S GetRandom(EntityUid entity);

    /// <inheritdoc cref="GetRandom()"/>
    Xoroshiro64S GetRandom(NetEntity netEntity);

    /// <inheritdoc cref="GetRandom()"/>
    Xoroshiro64S GetRandom(long seed);

    /// <summary>
    /// Get random <see cref="int"/> value.
    /// </summary>
    public int Next()
    {
        return GetRandom().Next();
    }

    /// <inheritdoc cref="Next()"/>
    public int Next(EntityUid entity)
    {
        return GetRandom(entity).Next();
    }

    /// <inheritdoc cref="Next()"/>
    public int Next(NetEntity netEntity)
    {
        return GetRandom(netEntity).Next();
    }

    /// <inheritdoc cref="Next()"/>
    public int Next(long seed)
    {
        return GetRandom(seed).Next();
    }

    /// <inheritdoc cref="Next()"/>
    public int Next(ref Xoroshiro64S random)
    {
        return random.Next();
    }
}
