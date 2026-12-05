using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using TerrariaApi.Server;
using TShockAPI;
using static TShockAPI.GetDataHandlers;

namespace BangunInstan
{
    [ApiVersion(2, 1)]
    public class Plugin : TerrariaPlugin
    {
        const int Edge = 10;  // jarak aman dari tepi dunia

        public override string Name => "BangunInstan";
        public override string Author => "Kamu";
        public override string Description => "Arena, hellevator, dan Magic Box instan dengan melempar item";
        public override Version Version => new Version(4, 0, 0);

        // Anchor menghitung titik bangun dari posisi pemain: (kolom, baris tanah, arah)
        record Trigger(int ItemId, string Name, string Permission,
            Func<int, int, int, (int X, int Y)> Anchor, Func<int, int, int, Plan> Create);

        // Kunci: nomor proyektil item yang dilempar
        readonly Dictionary<int, Trigger> triggers = new();
        // Lemparan yang baru diproses, supaya paket susulan tidak membangun dua kali
        readonly Dictionary<(int Owner, int Identity), DateTime> recent = new();
        Config config;
        BuildJob job;

        // Label per item pemicu (ID item -> nama baru), dan item terakhir yang dipegang tiap pemain
        readonly Dictionary<int, string> labels = new();
        readonly Dictionary<int, (int Item, int Tick)> held = new();
        int tick;

        public Plugin(Main game) : base(game)
        {
            Order = 1;  // dijalankan setelah pemeriksaan bawaan TShock
        }

        public override void Initialize()
        {
            config = Config.Load();

            // World Globe (item 4766, proyektil 869) -> arena terbuka
            triggers[869] = new(4766, "Open Magic Arena", "bangun.arena",
                (x, ground, dir) => (x, ground),
                Blueprints.OpenArena);

            // Moon Globe (item 5285, proyektil 996) -> hellevator, pintunya setinggi tanah
            triggers[996] = new(5285, "Magic Hellevator", "bangun.hellevator",
                (x, ground, dir) => (x - 2, ground - 8),
                Blueprints.Hellevator);

            // Tree Globe (item 4765, proyektil 868) -> Magic Box di atas kepala pemain
            triggers[868] = new(4765, "Magic Box", "bangun.rumah",
                (x, ground, dir) => (x - 2, ground - 5),  // tepat di atas kepala, tengahnya sejajar pemain
                Blueprints.MagicBox);

            // Sparkle Slime Balloon (item 4986, proyektil 936) -> Magic Closed Arena
            triggers[936] = new(4986, "Magic Closed Arena", "bangun.arenatertutup",
                (x, ground, dir) => (x, ground),
                Blueprints.ClosedArena);

            foreach (var t in triggers.Values) labels[t.ItemId] = t.Name;

            GetDataHandlers.NewProjectile += OnNewProjectile;
            ServerApi.Hooks.GameUpdate.Register(this, OnUpdate);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                GetDataHandlers.NewProjectile -= OnNewProjectile;
                ServerApi.Hooks.GameUpdate.Deregister(this, OnUpdate);
            }
            base.Dispose(disposing);
        }

        // Pemain melempar item pemicu -> proyektilnya ditahan server, diganti bangunan
        void OnNewProjectile(object sender, NewProjectileEventArgs args)
        {
            if (args.Handled || !triggers.TryGetValue(args.Type, out Trigger trigger)) return;

            TSPlayer player = args.Player;

            // Tanpa izin: item berfungsi seperti biasa
            if (!player.HasPermission(trigger.Permission)) return;

            // Server tidak membuat proyektilnya, jadi efek asli item tidak dijalankan
            args.Handled = true;

            var key = ((int)args.Owner, (int)args.Identity);
            DateTime now = DateTime.UtcNow;
            if (recent.TryGetValue(key, out DateTime last) && (now - last).TotalSeconds < 3) return;
            recent[key] = now;

            string problem = TryStart(player, trigger);
            if (problem != null)
            {
                player.SendErrorMessage(problem);
                player.GiveItem(trigger.ItemId, 1);  // item dikembalikan
            }
        }

        // null = berhasil dimulai
        string TryStart(TSPlayer player, Trigger trigger)
        {
            if (job != null) return "Tunggu bangunan sebelumnya selesai.";

            // Posisi: tengah badan pemain dan baris tanah di bawah kakinya
            var body = player.TPlayer;
            int column = (int)((body.position.X + body.width / 2) / 16);
            int ground = (int)Math.Round((body.position.Y + body.height) / 16.0);
            int direction = body.direction == -1 ? -1 : 1;

            var (x, y) = trigger.Anchor(column, ground, direction);

            // Cek kasar dulu supaya pembuat rencana tidak keluar dari dunia
            if (x < Edge || y < Edge || x >= Main.maxTilesX - Edge || y >= Main.maxTilesY - Edge)
                return "Terlalu dekat dengan tepi dunia.";

            Plan plan = trigger.Create(x, y, direction);
            if (plan == null) return "Terlalu dalam. Gunakan lebih ke atas.";

            bool outside = plan.Steps.Count == 0 || plan.Steps.Any(s =>
                s.X < Edge || s.Y < Edge || s.X >= Main.maxTilesX - Edge || s.Y >= Main.maxTilesY - Edge);
            if (outside) return "Terlalu dekat dengan tepi dunia.";

            // Hormati proteksi spawn dan region
            bool allowed = plan.Steps
                .Select(s => (s.X, s.Y))
                .Distinct()
                .All(p => player.HasBuildPermission(p.X, p.Y, false));
            if (!allowed) return "Sebagian area ini terproteksi.";

            job = new BuildJob(player, trigger.Name, plan);
            player.SendInfoMessage($"Membangun {trigger.Name}...");
            return null;
        }

        // Nama item tidak bisa diubah di inventori, jadi tampilkan teks melayang di atas pemain
        // saat item pemicu dipegang (sekali saat berganti item, lalu diulang tiap 4 detik)
        void ShowLabels()
        {
            foreach (TSPlayer player in TShock.Players)
            {
                if (player == null || !player.Active) continue;

                int item = player.SelectedItem?.type ?? 0;
                if (!labels.TryGetValue(item, out string label))
                {
                    held.Remove(player.Index);
                    continue;
                }

                if (held.TryGetValue(player.Index, out var last) && last.Item == item && tick - last.Tick < 240) continue;
                held[player.Index] = (item, tick);

                // Teks melayang berwarna emas (warna dikirim sebagai angka ABGR), muncul di atas kepala pemain
                var pos = player.TPlayer.position;
                player.SendData(PacketTypes.CreateCombatTextExtended, label,
                    unchecked((int)0xFF00D7FF), pos.X, pos.Y - 16);
            }
        }

        void OnUpdate(EventArgs args)
        {
            if (job != null && job.Step(Math.Max(1, config.OpsPerTick)))
                job = null;

            if (++tick % 20 == 0) ShowLabels();
        }
    }
}
