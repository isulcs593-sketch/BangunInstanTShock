using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using TShockAPI;

namespace BangunInstan
{
    // Satu pekerjaan membangun, dicicil sedikit demi sedikit
    public class BuildJob
    {
        // Peti, lemari, altar yang sudah ada: tidak dikenai langkah apa pun
        static readonly HashSet<int> Protected = new() { 21, 26, 88, 237, 467 };

        readonly string name;
        readonly Plan plan;
        int index;
        int failed;

        public TSPlayer Player { get; }

        public BuildJob(TSPlayer player, string name, Plan plan)
        {
            Player = player;
            this.name = name;
            this.plan = plan;
        }

        // Mengembalikan true kalau sudah selesai
        public bool Step(int count)
        {
            int stop = Math.Min(index + count, plan.Steps.Count);
            for (; index < stop; index++)
            {
                try
                {
                    var step = plan.Steps[index];
                    var tile = Main.tile[step.X, step.Y];
                    if (!(tile.active() && Protected.Contains(tile.type))) step.Run();
                }
                catch (Exception ex)
                {
                    if (failed++ == 0) TShock.Log.ConsoleError($"[BangunInstan] {ex}");
                }
            }

            if (index < plan.Steps.Count) return false;

            Sync();
            if (Player.Active)
            {
                if (failed == 0) Player.SendSuccessMessage($"{name} selesai!");
                else Player.SendErrorMessage($"{name}: {failed} langkah error, cek log server.");
            }
            return true;
        }

        // Kirim hasilnya ke semua pemain, per potongan 50x50
        void Sync()
        {
            const int Size = 50, Pad = 3;
            int left = plan.Steps.Min(s => s.X) - Pad, right = plan.Steps.Max(s => s.X) + Pad;
            int top = plan.Steps.Min(s => s.Y) - Pad, bottom = plan.Steps.Max(s => s.Y) + Pad;

            for (int x = left; x <= right; x += Size)
            {
                for (int y = top; y <= bottom; y += Size)
                {
                    int width = Math.Min(Size, right + 1 - x);
                    int height = Math.Min(Size, bottom + 1 - y);
                    TSPlayer.All.SendTileRect((short)x, (short)y, (byte)width, (byte)height);
                }
            }
        }
    }
}
