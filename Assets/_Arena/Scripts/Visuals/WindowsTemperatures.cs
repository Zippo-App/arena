using System;
using System.Runtime.InteropServices;

namespace Arena.Visuals
{
    /// <summary>
    /// What Windows tells to every program, without administrator rights or drivers. The graphics card uses the
    /// same source as Task Manager. The processor uses the thermal zones of the mainboard, which many desktop
    /// PCs do not have: reading the sensor inside the processor would need a driver.
    /// </summary>
    public sealed class WindowsTemperatures : ITemperatures
    {
        private const float KelvinOffset = 273.15f;
        /// <summary>Outside these limits the sensor is missing or reports a fixed number.</summary>
        private const float MinCelsius = 5f;
        private const float MaxCelsius = 125f;
        private const string ZoneCounter = @"\Thermal Zone Information(*)\High Precision Temperature";
        private const uint FormatDouble = 0x200;
        private const int AdapterPerformance = 62;
        private const int MaxAdapters = 16;

        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterInfo
        {
            public uint Handle;
            public uint LuidLow;
            public int LuidHigh;
            public uint Sources;
            public int PreciseRegions;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterList
        {
            public uint Count;
            public IntPtr Adapters;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterQuery
        {
            public uint Handle;
            public int Type;
            public IntPtr Data;
            public uint Size;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterPerformanceData
        {
            public uint PhysicalAdapterIndex;
            public ulong MemoryFrequency;
            public ulong MaxMemoryFrequency;
            public ulong MaxMemoryFrequencyOverclocked;
            public ulong MemoryBandwidth;
            public ulong PcieBandwidth;
            public uint FanRpm;
            public uint Power;
            /// <summary>Tenths of a degree.</summary>
            public uint Temperature;
            public byte PowerStateOverride;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterHandle
        {
            public uint Handle;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CounterItem
        {
            public IntPtr Name;
            public uint Status;
            public double Value;
        }

        [DllImport("gdi32.dll")] private static extern int D3DKMTEnumAdapters2(ref AdapterList list);
        [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(ref AdapterQuery query);
        [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(ref AdapterHandle adapter);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQueryW(string source, IntPtr userData, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr userData, out IntPtr counter);
        [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
        [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(IntPtr query);

        public void Read(out float? cpu, out float? gpu)
        {
            cpu = Try(ReadZones);
            gpu = Try(ReadAdapters);
        }

        private static float? Try(Func<float?> read)
        {
            try
            {
                return read();
            }
            // Older versions of Windows do not have these functions.
            catch (Exception error) when (error is EntryPointNotFoundException || error is DllNotFoundException)
            {
                return null;
            }
        }

        /// <summary>With two graphics cards the hottest is the one that is drawing the game.</summary>
        private static float? ReadAdapters()
        {
            int infoSize = Marshal.SizeOf<AdapterInfo>();
            int dataSize = Marshal.SizeOf<AdapterPerformanceData>();
            IntPtr adapters = Marshal.AllocHGlobal(infoSize * MaxAdapters);
            IntPtr data = Marshal.AllocHGlobal(dataSize);
            try
            {
                var list = new AdapterList { Count = MaxAdapters, Adapters = adapters };
                if (D3DKMTEnumAdapters2(ref list) != 0) return null;

                float? hottest = null;
                for (int index = 0; index < list.Count; index++)
                {
                    var adapter = new AdapterHandle { Handle = Marshal.PtrToStructure<AdapterInfo>(adapters + index * infoSize).Handle };
                    Marshal.StructureToPtr(new AdapterPerformanceData(), data, false);
                    var query = new AdapterQuery { Handle = adapter.Handle, Type = AdapterPerformance, Data = data, Size = (uint)dataSize };
                    if (D3DKMTQueryAdapterInfo(ref query) == 0)
                        hottest = Hottest(hottest, Marshal.PtrToStructure<AdapterPerformanceData>(data).Temperature / 10f);
                    D3DKMTCloseAdapter(ref adapter);
                }
                return hottest;
            }
            finally
            {
                Marshal.FreeHGlobal(adapters);
                Marshal.FreeHGlobal(data);
            }
        }

        private static float? ReadZones()
        {
            if (PdhOpenQueryW(null, IntPtr.Zero, out IntPtr query) != 0) return null;
            IntPtr items = IntPtr.Zero;
            try
            {
                if (PdhAddEnglishCounterW(query, ZoneCounter, IntPtr.Zero, out IntPtr counter) != 0) return null;
                if (PdhCollectQueryData(query) != 0) return null;

                uint size = 0;
                // The first call only tells how much memory is needed.
                PdhGetFormattedCounterArrayW(counter, FormatDouble, ref size, out _, IntPtr.Zero);
                if (size == 0) return null;
                items = Marshal.AllocHGlobal((int)size);
                if (PdhGetFormattedCounterArrayW(counter, FormatDouble, ref size, out uint count, items) != 0) return null;

                float? hottest = null;
                for (int index = 0; index < count; index++)
                {
                    var item = Marshal.PtrToStructure<CounterItem>(items + index * Marshal.SizeOf<CounterItem>());
                    // 0 and 1 are the two states of valid data.
                    if (item.Status <= 1) hottest = Hottest(hottest, (float)(item.Value / 10.0) - KelvinOffset);
                }
                return hottest;
            }
            finally
            {
                if (items != IntPtr.Zero) Marshal.FreeHGlobal(items);
                PdhCloseQuery(query);
            }
        }

        private static float? Hottest(float? current, float celsius)
        {
            if (celsius < MinCelsius || celsius > MaxCelsius) return current;
            return current.HasValue ? Math.Max(current.Value, celsius) : celsius;
        }
    }
}
