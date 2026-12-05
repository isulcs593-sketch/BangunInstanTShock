using System;
using System.Collections.Generic;
using Terraria;

namespace BangunInstan
{
    // Dipindahkan dari Content/Function.js milik mod TL Pro "Magic Builder (Fan Made)".
    // Nama fungsi dan angkanya sengaja dibuat sama supaya mudah dibandingkan.
    public readonly record struct Step(int X, int Y, Action Run);

    // Daftar langkah membangun, dikerjakan berurutan
    public class Plan
    {
        public List<Step> Steps { get; } = new();

        void Add(int x, int y, Action run) => Steps.Add(new Step(x, y, run));

        public void KillTile(int x, int y) => Add(x, y, () => WorldGen.KillTile(x, y, false, false, true));

        public void KillWall(int x, int y) => Add(x, y, () => WorldGen.KillWall(x, y, false));

        public void ClearLiquid(int x, int y) => Add(x, y, () => Main.tile[x, y].liquid = 0);

        // Hapus paksa blok, cairan, dan (opsional) dinding
        public void Erase(int x, int y, bool eraseWall) => Add(x, y, () =>
        {
            var tile = Main.tile[x, y];
            tile.type = 0;
            tile.liquid = 0;
            if (eraseWall) tile.wall = 0;
            tile.active(false);
        });

        public void PlaceTile(int x, int y, int type, int style = 0, bool forced = true) =>
            Add(x, y, () => WorldGen.PlaceTile(x, y, type, true, forced, -1, style));

        // Hanya kalau petaknya kosong
        public void PlaceTileIfEmpty(int x, int y, int type, int style, bool orLiquid) => Add(x, y, () =>
        {
            var tile = Main.tile[x, y];
            if (tile.type == 0 || (orLiquid && tile.liquid > 0))
                WorldGen.PlaceTile(x, y, type, true, true, -1, style);
        });

        public void PlaceWall(int x, int y, int type) => Add(x, y, () => WorldGen.PlaceWall(x, y, type, true));

        public void PlaceObject(int x, int y, int type, int style, int dir) =>
            Add(x, y, () => WorldGen.PlaceObject(x, y, type, true, style, 0, -1, dir));
    }

    // Theme: 0 = blok, 1 = dinding, 4 = kosongkan
    public record Piece(int Theme, int? Type = null);

    public static class theme
    {
        public static Piece Tile(int id) => new Piece(0, id);
        public static Piece Wall(int id) => new Piece(1, id);
        public static Piece Glass() => new Piece(1, 21);
        public static Piece Clear() => new Piece(4);
    }

    public class Builder
    {
        public int xAnchor;
        public int yAnchor;
        readonly int direction;
        readonly List<(int X, int Y, Piece P, int Style)> tileLayouts = new();
        readonly List<(int X, int Y, int Id, int Style, int Dir)> furnitureLayouts = new();

        public Builder(int direction)
        {
            this.direction = direction;
        }

        public void LayoutTile(int X, int Y, Piece type, int style = 0)
        {
            tileLayouts.Add((X * direction + xAnchor, Y + yAnchor, type, style));
        }

        public void LayoutHLine(int X, int Y, int length, Piece type, int style = 0)
        {
            for (int i = 0; i < length; i++) LayoutTile(X + i, Y, type, style);
        }

        public void LayoutVLine(int X, int Y, int length, Piece type, int style = 0)
        {
            for (int i = 0; i < length; i++) LayoutTile(X, Y + i, type, style);
        }

        public void LayoutFilledBox(int X, int Y, int width, int height, Piece type, int style = 0)
        {
            for (int i = 0; i < width; i++)
                for (int j = 0; j < height; j++)
                    LayoutTile(X + i, Y + j, type, style);
        }

        public void LayoutFurniture(int X, int Y, int furnitureID, int rStyle = 0, int fDir = -1)
        {
            furnitureLayouts.Add((X * direction + xAnchor, Y + yAnchor, furnitureID, rStyle, fDir * direction));
        }

        public void PlaceAllLayouts(Plan plan, int mX, int mY)
        {
            foreach (var t in tileLayouts)
            {
                int x = mX + t.X, y = mY + t.Y;
                int id = t.P.Type ?? t.Style;

                if (t.P.Theme == 4) { plan.KillTile(x, y); plan.KillWall(x, y); }
                else if (t.P.Theme == 0) plan.PlaceTile(x, y, id);
                else if (t.P.Theme == 1) plan.PlaceWall(x, y, id);
            }

            foreach (var f in furnitureLayouts)
                plan.PlaceObject(mX + f.X, mY + f.Y, f.Id, f.Style, f.Dir);
        }
    }

    public static class Blueprints
    {
        static readonly Piece TILE = new Piece(0);
        static readonly Piece WALL = new Piece(1);
        static readonly Piece CLEAR = new Piece(4);

        // ---------------- HELLEVATOR ----------------
        public static Plan Hellevator(int mX, int mY, int pDir)
        {
            int stationY = Main.UnderworldLayer + 50;
            if (mY + 13 >= stationY) return null;  // terlalu dalam

            var plan = new Plan();
            var builder = new Builder(1);

            builder.LayoutFilledBox(-2, -10, 9, 25, CLEAR);  // selebar bangunan saja, tanah di kiri-kanan tidak digali

            builder.LayoutVLine(-2, 0, 13, TILE, 38);
            builder.LayoutVLine(6, 0, 13, TILE, 38);

            int roofBaseY = 0;
            builder.LayoutHLine(-3, roofBaseY, 11, TILE, 38);

            for (int i = 1; i <= 4; i++)
            {
                int leftX = -2 + i;
                int rightX = 6 - i;
                int currentY = roofBaseY - i;

                builder.LayoutTile(leftX - 1, currentY, TILE, 38);
                builder.LayoutTile(leftX, currentY, TILE, 38);
                builder.LayoutTile(rightX + 1, currentY, TILE, 38);
                builder.LayoutTile(rightX, currentY, TILE, 38);

                for (int fillX = leftX + 1; fillX < rightX; fillX++)
                {
                    builder.LayoutTile(fillX, currentY, WALL, 1);
                }
            }

            builder.LayoutTile(2, roofBaseY - 5, TILE, 38);

            for (int wx = 0; wx <= 4; wx++)
            {
                for (int wy = 3; wy <= 5; wy++)
                {
                    builder.LayoutTile(wx, wy, theme.Glass());
                }
            }

            builder.LayoutTile(-2, 8, TILE, 38);
            builder.LayoutTile(6, 8, TILE, 38);
            builder.LayoutTile(-2, 4, TILE, 38);
            builder.LayoutTile(6, 4, TILE, 38);
            builder.LayoutTile(-2, 5, CLEAR);
            builder.LayoutTile(-2, 6, CLEAR);
            builder.LayoutTile(-2, 7, CLEAR);
            builder.LayoutTile(6, 5, CLEAR);
            builder.LayoutTile(6, 6, CLEAR);
            builder.LayoutTile(6, 7, CLEAR);

            builder.LayoutFilledBox(-1, 1, 7, 12, WALL, 1);
            for (int r = 1; r < 13; r++)
            {
                builder.LayoutTile(2, r, TILE, 213);
            }

            builder.LayoutFurniture(-2, 7, 10, 0, 1);
            builder.LayoutFurniture(6, 7, 10, 0, -1);

            builder.PlaceAllLayouts(plan, mX, mY);

            int cLX = mX;
            int cRX = mX + 4;
            int cLY = mY + 2;

            plan.PlaceTile(cLX, cLY, 19, 43);
            plan.PlaceTile(cRX, cLY, 19, 43);

            for (int tx = -1; tx <= 5; tx++)
            {
                int targetX = mX + tx;
                plan.PlaceTile(targetX, mY + 8, 19, 43);
                plan.PlaceTile(targetX, mY + 12, 19, 43);
            }

            plan.PlaceTile(cLX, mY + 1, 4);
            plan.PlaceTile(cRX, mY + 1, 4);

            Shaft(plan, mX + 2, mY + 13, stationY);
            return plan;
        }

        static void Shaft(Plan plan, int x, int startY, int stationY)
        {
            const int LEBAR_GAP = 4;

            for (int y = startY; y < stationY; y++)
            {
                for (int w = -LEBAR_GAP - 3; w <= LEBAR_GAP + 3; w++)
                {
                    plan.ClearLiquid(x + w, y);
                }

                for (int w = -LEBAR_GAP - 2; w <= LEBAR_GAP + 2; w++)
                {
                    int curX = x + w;
                    bool isSideArea = Math.Abs(w) > LEBAR_GAP;
                    bool isTorchRow = y % 10 == 0;
                    bool isFoundationRow = (y - 1) % 10 == 0;

                    // Tanah di luar dinding lorong dibiarkan utuh supaya tidak ada ruang kosong
                    if (!isSideArea)
                    {
                        plan.KillTile(curX, y);
                        plan.PlaceWall(curX, y, 1);
                    }
                }

                plan.PlaceTile(x - LEBAR_GAP, y, 38);
                plan.PlaceTile(x + LEBAR_GAP, y, 38);
                plan.PlaceTile(x, y, 213);

                if (y % 10 == 0)
                {
                    foreach (int sideX in new[] { -LEBAR_GAP, LEBAR_GAP })
                    {
                        int holeX = x + sideX;
                        int pocketX = (sideX > 0) ? holeX + 1 : holeX - 1;
                        int baseY = y;

                        for (int dy = -1; dy <= 2; dy++)
                        {
                            plan.KillTile(pocketX, baseY + dy);
                        }

                        plan.KillTile(holeX, baseY);

                        plan.PlaceTile(pocketX, baseY - 1, 38);
                        int backX = (sideX > 0) ? pocketX + 1 : pocketX - 1;
                        for (int dy = -1; dy <= 2; dy++)
                        {
                            plan.PlaceTile(backX, baseY + dy, 38);
                        }

                        plan.PlaceWall(pocketX, baseY, 1);
                        plan.PlaceTile(pocketX, baseY, 4);

                        plan.PlaceTile(pocketX, baseY + 1, 38);
                        plan.PlaceTile(pocketX, baseY + 2, 38);

                        plan.PlaceTile(holeX, baseY + 1, 38);
                        plan.PlaceTile(holeX, baseY + 2, 38);
                    }
                }
            }

            UnderworldGate(plan, x, stationY);

            for (int w = -LEBAR_GAP - 1; w <= LEBAR_GAP + 1; w++)
            {
                plan.PlaceTile(x + w, stationY + 1, 38);
                plan.PlaceTile(x + w, stationY + 2, 38);
            }
        }

        static void UnderworldGate(Plan plan, int targetX, int targetY)
        {
            for (int x = -6; x <= 6; x++)
            {
                for (int y = -5; y <= 6; y++)
                {
                    plan.KillTile(targetX + x, targetY + y);
                    plan.KillWall(targetX + x, targetY + y);
                    plan.ClearLiquid(targetX + x, targetY + y);
                }
            }

            for (int x = -5; x <= 5; x++)
            {
                for (int y = -5; y <= 5; y++)
                {
                    plan.PlaceWall(targetX + x, targetY + y, 1);
                }
            }

            for (int dy = -1; dy <= 5; dy++)
            {
                plan.PlaceTile(targetX - 4, targetY - dy, 38);
                plan.PlaceTile(targetX + 4, targetY - dy, 38);
            }

            for (int i = 0; i <= 4; i++)
            {
                int currentY = targetY + i;
                int leftX = targetX - 4 + i;
                int rightX = targetX + 4 - i;
                plan.PlaceTile(leftX, currentY, 38);
                plan.PlaceTile(rightX, currentY, 38);
            }

            foreach (int dy in new[] { -1, -2, -3 })
            {
                plan.KillTile(targetX - 4, targetY + dy);
                plan.KillTile(targetX + 4, targetY + dy);
            }

            plan.PlaceObject(targetX - 4, targetY - 1, 10, 0, -1);
            plan.PlaceObject(targetX + 4, targetY - 1, 10, 0, 1);

            plan.PlaceTile(targetX - 3, targetY - 1, 4);
            plan.PlaceTile(targetX + 3, targetY - 1, 4);
        }

        // ---------------- ARENA TERBUKA ----------------
        public static Plan OpenArena(int tileX, int tileY, int pDir)
        {
            const int LANTAI = 5;
            const int LEBAR_ARENA = 180;
            const int TINGGI_LANTAI = 15;
            const int JUMLAH_TIANG = 7;
            const int JARAK_TIANG = LEBAR_ARENA / (JUMLAH_TIANG - 1);
            const int SAYAP_OFFSIDE = 25;

            var plan = new Plan();
            int startX = tileX - LEBAR_ARENA / 2;

            for (int f = 0; f < LANTAI; f++)
            {
                int currentY = tileY - (f * TINGGI_LANTAI);

                for (int px = 0; px <= LEBAR_ARENA; px++)
                {
                    plan.PlaceTileIfEmpty(startX + px, currentY, 19, 43, true);
                }

                foreach (int dir in new[] { -1, 1 })
                {
                    for (int sx = 1; sx <= SAYAP_OFFSIDE; sx++)
                    {
                        int checkX = (dir == -1) ? (startX - sx) : (startX + LEBAR_ARENA + sx);
                        plan.PlaceTileIfEmpty(checkX, currentY, 19, 43, false);
                    }
                }

                for (int t = 0; t < JUMLAH_TIANG; t++)
                {
                    int targetX = startX + (t * JARAK_TIANG);

                    for (int v = 1; v < TINGGI_LANTAI; v++)
                    {
                        int checkY = currentY - v;

                        plan.KillWall(targetX - 1, checkY);
                        plan.KillWall(targetX, checkY);
                        plan.KillWall(targetX + 1, checkY);

                        plan.PlaceWall(targetX - 1, checkY, 1);
                        plan.PlaceWall(targetX, checkY, 12);
                        plan.PlaceWall(targetX + 1, checkY, 1);
                    }

                    int tengahY = currentY - TINGGI_LANTAI / 2;
                    plan.PlaceTile(targetX, tengahY, 4);
                }
            }
            return plan;
        }

        // ---------------- ARENA TERTUTUP ----------------
        public static Plan ClosedArena(int tileX, int tileY, int pDir)
        {
            const int lebarArena = 180;
            const int lantai = 5;
            const int tinggiLantai = 15;
            const int jumlahTiang = 7;
            const int BLOK_PENUTUP = 26;
            const int JARAK_TIANG = lebarArena / (jumlahTiang - 1);

            var plan = new Plan();
            int startX = tileX - lebarArena / 2;
            int ujungKiri = startX - BLOK_PENUTUP;
            int ujungKanan = startX + lebarArena + BLOK_PENUTUP;
            int totalTinggi = lantai * tinggiLantai;

            for (int x = ujungKiri - 5; x <= ujungKanan + 5; x++)
            {
                for (int y = -1; y <= totalTinggi + 1; y++)
                {
                    bool isPillarWall = false;
                    for (int tIdx = 0; tIdx < jumlahTiang; tIdx++)
                    {
                        int tiangX = startX + (tIdx * JARAK_TIANG);
                        if (x >= tiangX - 1 && x <= tiangX + 1)
                        {
                            isPillarWall = true;
                            break;
                        }
                    }
                    plan.Erase(x, tileY - y, !isPillarWall);
                }

                for (int y = -1; y <= totalTinggi + 1; y++)
                {
                    int targetY = tileY - y;
                    bool isFrame = (x == ujungKiri || x == ujungKanan || y == -1 || y == totalTinggi + 1);
                    bool isInside = (x > ujungKiri && x < ujungKanan && y >= 0 && y <= totalTinggi);

                    if (isFrame)
                    {
                        plan.PlaceTile(x, targetY, 38);
                    }
                    else if (isInside)
                    {
                        plan.PlaceWall(x, targetY, 4);
                    }
                }

                if (x >= ujungKiri && x <= ujungKanan)
                {
                    for (int f = 0; f < lantai; f++)
                    {
                        int pY = tileY - (f * tinggiLantai);
                        int oborY = pY - tinggiLantai / 2;

                        plan.PlaceTile(x, pY, 19, 43);

                        if (x == ujungKiri + 1 || x == ujungKanan - 1)
                        {
                            plan.PlaceTile(x, oborY, 4);
                        }

                        int relativeX = x - startX;
                        if (relativeX >= 0 && relativeX % JARAK_TIANG == 0 && relativeX <= lebarArena)
                        {
                            for (int v = 1; v < tinggiLantai; v++)
                            {
                                int checkY = pY - v;
                                plan.KillWall(x - 1, checkY);
                                plan.KillWall(x, checkY);
                                plan.KillWall(x + 1, checkY);

                                plan.PlaceWall(x - 1, checkY, 1);
                                plan.PlaceWall(x, checkY, 12);
                                plan.PlaceWall(x + 1, checkY, 1);
                            }
                            plan.PlaceTile(x, oborY, 4);
                        }
                    }
                }
            }
            return plan;
        }

        // ---------------- MAGIC BOX (rumah NPC 6x12) ----------------
        public static Plan MagicBox(int mX, int mY, int pDir)
        {
            var plan = new Plan();
            var builder = new Builder(1);

            // Tambahan: kosongkan areanya dulu supaya bentuknya utuh walau dibangun di tanah
            for (int fy = -11; fy <= 0; fy++)
            {
                for (int fx = 0; fx <= 5; fx++)
                {
                    plan.KillTile(mX + fx, mY + fy);
                    plan.KillWall(mX + fx, mY + fy);
                    plan.ClearLiquid(mX + fx, mY + fy);
                }
            }

            builder.LayoutFilledBox(1, -10, 4, 10, theme.Wall(4));

            // Lantai: bata, platform, bata, platform, platform, bata (sesuai tampilan di game)
            builder.LayoutTile(2, 0, theme.Tile(38));
            builder.LayoutHLine(0, -11, 6, theme.Tile(38));
            builder.LayoutVLine(0, -11, 12, theme.Tile(38));
            builder.LayoutVLine(5, -11, 12, theme.Tile(38));

            builder.LayoutTile(1, 0, theme.Tile(19));
            builder.LayoutTile(3, 0, theme.Tile(19));
            builder.LayoutTile(4, 0, theme.Tile(19));

            builder.LayoutFurniture(1, -1, 15, 0, 1);
            builder.LayoutFurniture(3, -1, 18, 0, 1);

            builder.PlaceAllLayouts(plan, mX, mY);

            plan.PlaceTile(mX + 3, mY - 9, 4, 0, false);

            for (int fy = -11; fy <= 0; fy++)
            {
                for (int fx = 0; fx <= 5; fx++)
                {
                    if (fx == 0 || fx == 5 || fy == 0 || fy == -11)
                    {
                        plan.KillWall(mX + fx, mY + fy);
                    }
                }
            }
            return plan;
        }
    }
}
