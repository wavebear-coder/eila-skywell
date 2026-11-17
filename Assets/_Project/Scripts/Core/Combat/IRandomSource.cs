namespace ProjectJ.Core.Combat
{
    /// <summary>Injectable randomness so combat math stays deterministic in tests.</summary>
    public interface IRandomSource
    {
        /// <summary>Returns a value in [0, 1).</summary>
        float NextFloat();
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly System.Random _random;

        public SystemRandomSource(int? seed = null)
        {
            _random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        public float NextFloat() => (float)_random.NextDouble();
    }
}
