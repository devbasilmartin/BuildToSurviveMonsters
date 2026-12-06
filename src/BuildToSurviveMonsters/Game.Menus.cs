using System;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

// Full-screen and pop-up screens: pause, game over, help, crafting table and chest.
public partial class Game
{
    void DrawPauseScreen()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();
        DrawRectangle(0, 0, sw, sh, new Color((byte)0,(byte)0,(byte)0,(byte)160));

        // Panel
        DrawRectangle(sw/2-230, sh/2-140, 460, 440, new Color((byte)15,(byte)15,(byte)20,(byte)200));

        string title = "PAUSED";
        DrawText(title, sw/2 - MeasureText(title,40)/2, sh/2 - 130, 40, Color.White);

        string prestige = _prestigeLevel > 0 ? $"   ★{_prestigeLevel} Prestige" : "";
        string stats = $"Night {_dnc.NightCount}   Kills: {_killCount}   Deaths: {_deathCount}{prestige}";
        DrawText(stats, sw/2 - MeasureText(stats,20)/2, sh/2 - 80, 20, Color.LightGray);

        int mins = (int)_timePlayed / 60, secs = (int)_timePlayed % 60;
        string timeStr = $"Time: {mins}:{secs:D2}   Turret: {_turretFireInterval:0.0}s/shot";
        DrawText(timeStr, sw/2 - MeasureText(timeStr,16)/2, sh/2 - 56, 16, Color.Gray);

        // Achievements
        DrawLine(sw/2 - 200, sh/2 - 36, sw/2 + 200, sh/2 - 36, new Color((byte)60,(byte)60,(byte)80,(byte)255));
        DrawText("ACHIEVEMENTS", sw/2 - MeasureText("ACHIEVEMENTS",16)/2, sh/2 - 28, 16,
            new Color((byte)200,(byte)160,(byte)50,(byte)255));
        if (_achievements != null)
        {
            for (int i = 0; i < _achievements.Length; i++)
            {
                int row = i % 4, col = i / 4;
                int ax = sw/2 - 220 + col * 230;
                int ay = sh/2 - 8 + row * 22;
                bool done = _achievements[i].Unlocked;
                DrawText(done ? "[X]" : "[ ]", ax, ay, 14, done ? Color.Green : Color.DarkGray);
                DrawText(_achievements[i].Name, ax + 30, ay, 14, done ? Color.LightGray : Color.DarkGray);
            }
        }

        // Controls
        DrawLine(sw/2 - 200, sh/2 + 86, sw/2 + 200, sh/2 + 86, new Color((byte)60,(byte)60,(byte)80,(byte)255));
        DrawText("ESC — Resume",  sw/2 - MeasureText("ESC — Resume",18)/2,  sh/2 + 96,  18, Color.White);
        DrawText("R — Restart",   sw/2 - MeasureText("R — Restart",18)/2,   sh/2 + 120, 18, Color.White);
        DrawText("Q — Quit Game", sw/2 - MeasureText("Q — Quit Game",18)/2, sh/2 + 144, 18,
            new Color((byte)210,(byte)70,(byte)70,(byte)255));

        // Session scoreboard
        if (_topScores.Count > 0)
        {
            DrawLine(sw/2 - 200, sh/2 + 172, sw/2 + 200, sh/2 + 172,
                new Color((byte)60,(byte)60,(byte)80,(byte)255));
            DrawText("BEST RUNS THIS SESSION",
                sw/2 - MeasureText("BEST RUNS THIS SESSION",14)/2, sh/2 + 178, 14,
                new Color((byte)200,(byte)160,(byte)50,(byte)255));
            for (int i = 0; i < _topScores.Count; i++)
            {
                var s = _topScores[i];
                int sm = (int)s.PlayTime / 60, ss = (int)s.PlayTime % 60;
                string line = $"#{i+1}  Night {s.Nights}  |  {s.Kills} kills  |  {sm}:{ss:D2}";
                DrawText(line, sw/2 - MeasureText(line,13)/2, sh/2 + 196 + i * 18, 13, Color.LightGray);
            }
        }
    }

    void DrawGameOver()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();
        DrawRectangle(0, 0, sw, sh, new Color((byte)0,(byte)0,(byte)0,(byte)150));
        string msg = "YOU DIED";
        DrawText(msg, sw/2 - MeasureText(msg, 60)/2, sh/2 - 50, 60, Color.Red);
        string sub = $"Survived {_dnc.NightCount} night(s)  |  Kills: {_killCount}  |  Press R to restart";
        DrawText(sub, sw/2 - MeasureText(sub, 24)/2, sh/2 + 30, 24, Color.White);
    }

    void DrawHelpScreen()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();
        DrawRectangle(0, 0, sw, sh, new Color((byte)8,(byte)10,(byte)16,(byte)235));

        // Panel
        int pw = Math.Min(960, sw - 40), ph = Math.Min(620, sh - 30);
        int px = sw/2 - pw/2, py = sh/2 - ph/2;
        DrawRectangle(px, py, pw, ph, new Color((byte)18,(byte)20,(byte)28,(byte)255));
        DrawRectangleLines(px, py, pw, ph, new Color((byte)120,(byte)90,(byte)40,(byte)255));

        // Title
        string title = "BUILD TO SURVIVE: MONSTERS";
        DrawText(title, sw/2 - MeasureText(title, 34)/2, py + 22, 34,
            new Color((byte)230,(byte)180,(byte)70,(byte)255));
        string tag = "Mine by day  ·  Build your base  ·  Survive the night";
        DrawText(tag, sw/2 - MeasureText(tag, 16)/2, py + 62, 16, Color.Gray);
        DrawLine(px + 24, py + 92, px + pw - 24, py + 92,
            new Color((byte)70,(byte)60,(byte)40,(byte)255));

        int colY   = py + 108;
        int leftX  = px + 32;
        int rightX = px + pw/2 + 16;

        // ── Left column: HOW TO PLAY (the flow) ──
        DrawText("HOW TO PLAY", leftX, colY, 20, new Color((byte)120,(byte)200,(byte)120,(byte)255));
        string[] flow =
        {
            "DAYTIME is safe. Mine wood, stone & iron",
            "(hold Left-Click with a pickaxe). Crack open",
            "loot crates with E.",
            "",
            "BUILD a base before dark: place walls, spike",
            "traps, turrets & torches with Right-Click.",
            "",
            "CRAFT at a Crafting Table (E nearby) — better",
            "weapons, armor, ammo, healing & explosives.",
            "",
            "NIGHT brings zombie waves. Survive til dawn.",
            "Each night is harder: runners, armoured,",
            "poison, bosses & giants. Clear a wave for",
            "bonus loot.",
            "",
            "LEVEL UP from kills for more HP & speed.",
            "Watch FOOD & H2O — eat (F), drink at water",
            "or in rain, and rest near a campfire.",
            "",
            "Die and you respawn briefly invincible.",
            "Hit max level, then Prestige (P) for power.",
        };
        for (int i = 0; i < flow.Length; i++)
            DrawText(flow[i], leftX, colY + 30 + i * 19, 15, Color.LightGray);

        // ── Right column: CONTROLS ──
        DrawText("CONTROLS", rightX, colY, 20, new Color((byte)120,(byte)180,(byte)230,(byte)255));
        (string key, string act)[] controls =
        {
            ("WASD / Arrows", "Move"),
            ("Space",         "Jump"),
            ("Shift (hold)",  "Sprint (uses stamina)"),
            ("Mouse",         "Look"),
            ("",              ""),
            ("Left Click",    "Shoot / Mine / Swing"),
            ("Right Click",   "Place block from hotbar"),
            ("1-9 / Wheel",   "Select hotbar slot"),
            ("Q",             "Throw explosive"),
            ("",              ""),
            ("F",             "Eat food"),
            ("E",             "Interact (crate / table)"),
            ("",              ""),
            ("H",             "Toggle this help"),
            ("Esc",           "Pause / close menu"),
            ("P",             "Prestige (at max level)"),
            ("R",             "Restart (when paused / dead)"),
        };
        for (int i = 0; i < controls.Length; i++)
        {
            int ry = colY + 30 + i * 19;
            if (controls[i].key.Length == 0) continue;
            DrawText(controls[i].key, rightX, ry, 15,
                new Color((byte)235,(byte)205,(byte)110,(byte)255));
            DrawText(controls[i].act, rightX + 130, ry, 15, Color.LightGray);
        }

        // Footer prompt (pulsing)
        float pulse = (MathF.Sin((float)GetTime() * 4f) + 1f) * 0.5f;
        byte fa = (byte)(int)(pulse * 120 + 135);
        string go = "Press  SPACE / ENTER  to play          (H anytime to reopen)";
        DrawText(go, sw/2 - MeasureText(go, 18)/2, py + ph - 36, 18,
            new Color((byte)255,(byte)230,(byte)120,fa));
    }

    void DrawCraftingUI()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();
        const int CraftVisible = 10;
        int pw = 440, ph = 80 + Math.Min(CraftVisible, Crafting.Recipes.Length) * 44;
        int px = sw/2 - pw/2, py = sh/2 - ph/2;

        DrawRectangle(px, py, pw, ph, new Color((byte)20,(byte)15,(byte)10,(byte)230));
        DrawRectangleLines(px, py, pw, ph, new Color((byte)160,(byte)100,(byte)40,(byte)255));
        DrawText("CRAFTING TABLE", px+pw/2 - MeasureText("CRAFTING TABLE",20)/2, py+12, 20,
            new Color((byte)220,(byte)160,(byte)60,(byte)255));
        DrawLine(px+10, py+38, px+pw-10, py+38, new Color((byte)100,(byte)70,(byte)30,(byte)255));

        int end = Math.Min(_recipeScrollOffset + CraftVisible, Crafting.Recipes.Length);
        for (int i = _recipeScrollOffset; i < end; i++)
        {
            var r   = Crafting.Recipes[i];
            int displayRow = i - _recipeScrollOffset;
            int ry   = py + 48 + displayRow * 44;
            bool locked = _player.Level < r.RequiredLevel;
            if (i == _selectedRecipe)
                DrawRectangle(px+6, ry-4, pw-12, 42,
                    locked ? new Color((byte)60,(byte)15,(byte)15,(byte)160)
                           : new Color((byte)60,(byte)40,(byte)15,(byte)160));
            bool can = !locked && Crafting.CanAfford(r, _player.Inventory);

            Color nameCol = locked ? Color.DarkGray : (can ? Color.White : Color.Gray);
            string prefix = displayRow < 9 ? $"[{displayRow+1}]" : "[ ]";
            DrawText($"{prefix}  {r.Name}", px+16, ry, 18, nameCol);

            if (locked)
                DrawText($"Requires Level {r.RequiredLevel}", px+32, ry+22, 13, Color.DarkGray);
            else
            {
                string costStr = Crafting.CostString(r, _player.Inventory);
                Color costCol  = can
                    ? new Color((byte)120,(byte)220,(byte)120,(byte)255)
                    : new Color((byte)200,(byte)80,(byte)80,(byte)255);
                DrawText(costStr, px+32, ry+22, 13, costCol);
            }
        }

        string footer = Crafting.Recipes.Length > CraftVisible
            ? $"↑↓ Navigate ({_recipeScrollOffset+1}-{Math.Min(_recipeScrollOffset+CraftVisible, Crafting.Recipes.Length)}/{Crafting.Recipes.Length})   Enter Craft   ESC Close"
            : "↑↓ Navigate   Enter Craft   ESC Close";
        DrawText(footer, px+pw/2 - MeasureText(footer,11)/2, py+ph-22, 11, Color.DarkGray);
    }

    void DrawChestUI()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();
        const int PW = 560, PH = 300;
        int px = sw/2 - PW/2, py = sh/2 - PH/2;

        DrawRectangle(px, py, PW, PH, new Color((byte)18,(byte)10,(byte)4,(byte)235));
        DrawRectangleLines(px, py, PW, PH, new Color((byte)160,(byte)100,(byte)30,(byte)255));
        string title = "CHEST";
        DrawText(title, px + PW/2 - MeasureText(title, 20)/2, py + 10, 20,
            new Color((byte)210,(byte)150,(byte)50,(byte)255));
        DrawLine(px+10, py+36, px+PW-10, py+36, new Color((byte)120,(byte)75,(byte)25,(byte)255));

        // Divider between the two panels
        int midX = px + PW/2;
        DrawLine(midX, py+42, midX, py+PH-44, new Color((byte)100,(byte)60,(byte)20,(byte)180));

        var ci = GetChestItems();
        var pi = GetPlayerItems();
        const int RowH = 26, StartY = 48, MaxRows = 8;

        // Panel headers
        Color chHdr = _chestPanel == 0
            ? new Color((byte)220,(byte)160,(byte)60,(byte)255) : Color.DarkGray;
        Color plHdr = _chestPanel == 1
            ? new Color((byte)220,(byte)160,(byte)60,(byte)255) : Color.DarkGray;
        DrawText("STORED", px+12, py+StartY, 14, chHdr);
        DrawText("YOUR PACK", midX+12, py+StartY, 14, plHdr);

        const int ListY = StartY + 20;

        // Chest column
        if (ci.Count == 0)
            DrawText("(empty)", px+18, py+ListY, 14, Color.DarkGray);
        else
            for (int i = 0; i < Math.Min(MaxRows, ci.Count); i++)
            {
                int ry = py + ListY + i * RowH;
                bool sel = _chestPanel == 0 && i == _chestCursor;
                if (sel) DrawRectangle(px+6, ry-2, PW/2-12, RowH-1,
                    new Color((byte)80,(byte)50,(byte)15,(byte)160));
                var (id, cnt) = ci[i];
                DrawText($"{(sel ? "►" : " ")} {Blocks.Get(id).Name}: {cnt}",
                    px+14, ry, 14, sel ? Color.White : Color.LightGray);
            }

        // Player column
        if (pi.Count == 0)
            DrawText("(empty)", midX+18, py+ListY, 14, Color.DarkGray);
        else
            for (int i = 0; i < Math.Min(MaxRows, pi.Count); i++)
            {
                int ry = py + ListY + i * RowH;
                bool sel = _chestPanel == 1 && i == _chestCursor;
                if (sel) DrawRectangle(midX+6, ry-2, PW/2-12, RowH-1,
                    new Color((byte)80,(byte)50,(byte)15,(byte)160));
                var (id, cnt) = pi[i];
                DrawText($"{(sel ? "►" : " ")} {Blocks.Get(id).Name}: {cnt}",
                    midX+14, ry, 14, sel ? Color.White : Color.LightGray);
            }

        const string Footer = "↑↓ Select   ←→ Switch Panel   Enter: Transfer All   E/ESC Close";
        DrawText(Footer, px + PW/2 - MeasureText(Footer, 11)/2, py+PH-28, 11, Color.DarkGray);
    }
}
