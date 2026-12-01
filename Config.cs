using System.IO;
using Newtonsoft.Json;
using TShockAPI;

namespace BangunInstan
{
    public class Config
    {
        // Jumlah langkah per update. Turunkan kalau server tersendat.
        public int OpsPerTick = 2000;

        public static string FilePath => Path.Combine(TShock.SavePath, "BangunInstan.json");

        public static Config Load()
        {
            if (File.Exists(FilePath))
                return JsonConvert.DeserializeObject<Config>(File.ReadAllText(FilePath)) ?? new Config();

            var config = new Config();
            File.WriteAllText(FilePath, JsonConvert.SerializeObject(config, Formatting.Indented));
            return config;
        }
    }
}
