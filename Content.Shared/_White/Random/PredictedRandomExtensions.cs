using Robust.Shared.Utility;

namespace Content.Shared._White.Random;

public static class PredictedRandomExtensions
{
    private const long SampleCount = 1L << 31;
    private const double DoubleFactor = 1.0 / SampleCount;

    #region Public API

    /// <param name="random">The <see cref="IPredictedRandom">random</see> instance to run on.</param>
    extension(IPredictedRandom random)
    {
        #region Next

        /// <summary>
        /// Get random <see cref="int"/> value in range of <paramref name="minValue"/> (included) and <paramref name="maxValue"/> (excluded).
        /// </summary>
        /// <param name="minValue">Random value should be greater or equal to this value.</param>
        /// <param name="maxValue">Random value should be less than this value.</param>
        public int Next(int minValue, int maxValue)
        {
            return MinMax(random.Next(), minValue, maxValue);
        }

        /// <inheritdoc cref="Next(IPredictedRandom, int, int)"/>
        public int Next(EntityUid entity, int minValue, int maxValue)
        {
            return MinMax(random.Next(entity), minValue, maxValue);
        }

        /// <inheritdoc cref="Next(IPredictedRandom, int, int)"/>
        public int Next(NetEntity netEntity, int minValue, int maxValue)
        {
            return MinMax(random.Next(netEntity), minValue, maxValue);
        }

        /// <inheritdoc cref="Next(IPredictedRandom, int, int)"/>
        public int Next(long seed, int minValue, int maxValue)
        {
            return MinMax(random.Next(seed), minValue, maxValue);
        }

        #endregion

        #region NextAngle

        /// <summary>
        /// Get random <see cref="Angle"/> value in range of 0 (included) and <see cref="MathF.Tau"/> (excluded).
        /// </summary>
        public Angle NextAngle()
        {
            return random.NextFloat() * MathF.Tau;
        }

        /// <inheritdoc cref="NextAngle(IPredictedRandom)"/>
        public Angle NextAngle(EntityUid entity)
        {
            return random.NextFloat(entity) * MathF.Tau;
        }

        /// <inheritdoc cref="NextAngle(IPredictedRandom)"/>
        public Angle NextAngle(NetEntity netEntity)
        {
            return random.NextFloat(netEntity) * MathF.Tau;
        }

        /// <inheritdoc cref="NextAngle(IPredictedRandom)"/>
        public Angle NextAngle(long seed)
        {
            return random.NextFloat(seed) * MathF.Tau;
        }

        /// <summary>
        /// Get random <see cref="Angle"/> value in range of <paramref name="minValue"/> (included) and <paramref name="maxValue"/> (excluded).
        /// </summary>
        /// <param name="minValue">Random value will be greater or equal to this value.</param>
        /// <param name="maxValue">Random value will be less than this value.</param>
        public Angle NextAngle(Angle minValue, Angle maxValue)
        {
            return random.NextFloat() * (maxValue - minValue) + minValue;
        }

        /// <inheritdoc cref="NextAngle(IPredictedRandom, Angle, Angle)"/>
        public Angle NextAngle(EntityUid entity, Angle minValue, Angle maxValue)
        {
            return random.NextFloat(entity) * (maxValue - minValue) + minValue;
        }

        /// <inheritdoc cref="NextAngle(IPredictedRandom, Angle, Angle)"/>
        public Angle NextAngle(NetEntity netEntity, Angle minValue, Angle maxValue)
        {
            return random.NextFloat(netEntity) * (maxValue - minValue) + minValue;
        }

        #endregion

        #region NextDouble

        /// <summary>
        /// Get random <see cref="double"/> value between 0 (included) and 1 (excluded).
        /// </summary>
        public double NextDouble()
        {
            return random.Next() * DoubleFactor;
        }

        /// <inheritdoc cref="NextDouble(IPredictedRandom)"/>
        public double NextDouble(EntityUid entity)
        {
            return random.Next(entity) * DoubleFactor;
        }

        /// <inheritdoc cref="NextDouble(IPredictedRandom)"/>
        public double NextDouble(NetEntity netEntity)
        {
            return random.Next(netEntity) * DoubleFactor;
        }

        /// <inheritdoc cref="NextDouble(IPredictedRandom)"/>
        public double NextDouble(long seed)
        {
            return random.Next(seed) * DoubleFactor;
        }

        #endregion

        #region NextFloat

        /// <summary>
        /// Get random <see cref="float"/> value between 0 (included) and 1 (excluded).
        /// </summary>
        public float NextFloat()
        {
            return UnitFloat(random.Next());
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom)"/>
        public float NextFloat(EntityUid entity)
        {
            return UnitFloat(random.Next(entity));
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom)"/>
        public float NextFloat(NetEntity netEntity)
        {
            return UnitFloat(random.Next(netEntity));
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom)"/>
        public float NextFloat(long seed)
        {
            return UnitFloat(random.Next(seed));
        }

        /// <summary>
        /// Get random <see cref="float"/> value in range of 0 (included) and <paramref name="maxValue"/> (excluded).
        /// </summary>
        /// <param name="maxValue">Random value should be less than this value.</param>
        public float NextFloat(float maxValue)
        {
            return MinMax(random.NextFloat(), 0f, maxValue);
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float)"/>
        public float NextFloat(EntityUid entity, float maxValue)
        {
            return MinMax(random.NextFloat(entity), 0f, maxValue);
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float)"/>
        public float NextFloat(NetEntity netEntity, float maxValue)
        {
            return MinMax(random.NextFloat(netEntity), 0f, maxValue);
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float)"/>
        public float NextFloat(long seed, float maxValue)
        {
            return MinMax(random.NextFloat(seed), 0f, maxValue);
        }

        /// <summary>
        /// Get random <see cref="float"/> value in range of <paramref name="minValue"/> (included) and <paramref name="maxValue"/> (excluded).
        /// </summary>
        /// <param name="minValue">Random value should be greater or equal to this value.</param>
        /// <param name="maxValue">Random value should be less than this value.</param>
        public float NextFloat(float minValue, float maxValue)
        {
            return MinMax(random.NextFloat(), minValue, maxValue);
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float, float)"/>
        public float NextFloat(EntityUid entity, float minValue, float maxValue)
        {
            return MinMax(random.NextFloat(entity), minValue, maxValue);
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float, float)"/>
        public float NextFloat(NetEntity netEntity, float minValue, float maxValue)
        {
            return MinMax(random.NextFloat(netEntity), minValue, maxValue);
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float, float)"/>
        public float NextFloat(long seed, float minValue, float maxValue)
        {
            return MinMax(random.NextFloat(seed), minValue, maxValue);
        }

        #endregion

        #region Pick

        /// <summary>
        /// Picks a random element from a collection.
        /// </summary>
        public T Pick<T>(IReadOnlyList<T> list)
        {
            var index = random.Next(0, list.Count);
            return list[index];
        }

        /// <inheritdoc cref="PredictedRandomExtensions.Pick{T}(IPredictedRandom, IReadOnlyList{T})"/>
        public T Pick<T>(EntityUid entity, IReadOnlyList<T> list)
        {
            var index = random.Next(entity, 0, list.Count);
            return list[index];
        }

        /// <inheritdoc cref="PredictedRandomExtensions.Pick{T}(IPredictedRandom, IReadOnlyList{T})"/>
        public T Pick<T>(NetEntity netEntity, IReadOnlyList<T> list)
        {
            var index = random.Next(netEntity, 0, list.Count);
            return list[index];
        }

        /// <inheritdoc cref="PredictedRandomExtensions.Pick{T}(IPredictedRandom, IReadOnlyList{T})"/>
        public T Pick<T>(long seed, IReadOnlyList<T> list)
        {
            var index = random.Next(seed, 0, list.Count);
            return list[index];
        }

        #endregion

        #region Prob

        /// <summary>
        /// Have a certain chance to return a boolean.
        /// </summary>
        /// <param name="chance">The chance to pass, from 0 to 1.</param>
        public bool Prob(float chance)
        {
            return Prob(random.NextDouble(), chance);
        }

        /// <inheritdoc cref="Prob(IPredictedRandom, float)"/>
        public bool Prob(EntityUid entity, float chance)
        {
            return Prob(random.NextDouble(entity), chance);
        }

        /// <inheritdoc cref="Prob(IPredictedRandom, float)"/>
        public bool Prob(NetEntity netEntity, float chance)
        {
            return Prob(random.NextDouble(netEntity), chance);
        }

        /// <inheritdoc cref="Prob(IPredictedRandom, float)"/>
        public bool Prob(long seed, float chance)
        {
            return Prob(random.NextDouble(seed), chance);
        }

        #endregion
    }

    /// <param name="random">The <see cref="Xoroshiro64S">random</see> instance to run on.</param>
    extension(ref Xoroshiro64S random)
    {
        /// <inheritdoc cref="Next(IPredictedRandom, int, int)"/>
        public int Next(int minValue, int maxValue)
        {
            return MinMax(random.Next(), minValue, maxValue);
        }

        /// <inheritdoc cref="NextAngle(IPredictedRandom)"/>
        public Angle NextAngle()
        {
            return random.NextFloat() * MathF.Tau;
        }

        /// <inheritdoc cref="NextAngle(IPredictedRandom, Angle, Angle)"/>
        public Angle NextAngle(Angle minValue, Angle maxValue)
        {
            return random.NextFloat() * (maxValue - minValue) + minValue;
        }

        /// <inheritdoc cref="NextDouble(IPredictedRandom)"/>
        public double NextDouble()
        {
            return random.Next() * DoubleFactor;
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom)"/>
        public float NextFloat()
        {
            return UnitFloat(random.Next());
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float)"/>
        public float NextFloat(float maxValue)
        {
            return MinMax(random.NextFloat(), 0f, maxValue);
        }

        /// <inheritdoc cref="NextFloat(IPredictedRandom, float, float)"/>
        public float NextFloat(float minValue, float maxValue)
        {
            return MinMax(random.NextFloat(), minValue, maxValue);
        }

        /// <inheritdoc cref="Pick{T}(IPredictedRandom, IReadOnlyList{T})"/>
        public T Pick<T>(IReadOnlyList<T> list)
        {
            var index = random.Next(0, list.Count);
            return list[index];
        }

        /// <inheritdoc cref="Prob(IPredictedRandom, float)"/>
        public bool Prob(float chance)
        {
            return Prob(random.NextDouble(), chance);
        }
    }

    #endregion

    #region Private API

    private static bool Prob(double value, float chance)
    {
        DebugTools.Assert(chance is <= 1 and >= 0, $"Chance must be in the range 0-1. It was {chance}.");

        return value < chance;
    }

    private static float MinMax(float value, float minValue, float maxValue)
    {
        var result = (float) (minValue + value * ((double) maxValue - minValue));
        return minValue < maxValue && result >= maxValue ? MathF.BitDecrement(maxValue) : result;
    }

    private static float UnitFloat(int value)
    {
        return (value >> 7) * (1f / (1 << 24));
    }

    private static int MinMax(int value, int minValue, int maxValue)
    {
        var width = (long) maxValue - minValue;
        return (int) (minValue + value * width / SampleCount);
    }

    #endregion
}