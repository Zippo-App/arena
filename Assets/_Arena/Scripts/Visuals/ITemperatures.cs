namespace Arena.Visuals
{
    /// <summary>Temperatures in Celsius, null when unknown. Called from a background thread, because some drivers are slow.</summary>
    public interface ITemperatures
    {
        void Read(out float? cpu, out float? gpu);
    }

    public sealed class NoTemperatures : ITemperatures
    {
        public void Read(out float? cpu, out float? gpu) => cpu = gpu = null;
    }
}
