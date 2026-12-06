using System;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

// The 2D heads-up display drawn over the 3D view: meters, hotbar, banners and minimap.
public partial class Game
{
    // Minimap cache
    const int MM_RANGE = 20;
    const int MM_SCALE = 2;
    const int MM_SIZE  = MM_RANGE * 2 * MM_SCALE; // 80px
    readonly Color[,] _mmColors = new Color[MM_RANGE * 2, MM_RANGE * 2];
    float _mmAge = 0f;
    bool  _mmDirty = true;

    void DrawHUD()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();

        // Crosshair
        DrawLine(sw/2 - 10, sh/2, sw/2 + 10, sh/2, Color.White);
        DrawLine(sw/2, sh/2 - 10, sw/2, sh/2 + 10, Color.White);

        // Left-click mode indicator
        {
            string mode = _player.IsGunSelected   ? "FIRE"
                        : _player.IsMeleeSelected  ? "MELEE"
                        : "MINE";
            Color modeCol = _player.IsGunSelected
                ? (_player.Ammo > 0 ? new Color((byte)120,(byte)220,(byte)120,(byte)200)
                                    : new Color((byte)225,(byte)90,(byte)90,(byte)220))
                : _player.IsMeleeSelected ? new Color((byte)235,(byte)200,(byte)110,(byte)200)
                                          : new Color((byte)150,(byte)200,(byte)235,(byte)200);
            DrawText(mode, sw/2 - MeasureText(mode, 12)/2, sh/2 + 16, 12, modeCol);
        }

        // Stamina bar
        {
            bool depleted = _player.Stamina <= 0;
            Color stCol = depleted ? Color.DarkGray
                        : _player.Sprinting ? new Color((byte)0,(byte)220,(byte)255,(byte)255)
                        : new Color((byte)0,(byte)160,(byte)200,(byte)255);
            DrawRectangle(10, sh - 110, 160, 8, Color.DarkGray);
            DrawRectangle(10, sh - 110, (int)(160f * _player.Stamina / 100f), 8, stCol);
            DrawText(_player.Sprinting ? "SPRINT" : "STAM", 176, sh - 112, 11, stCol);
        }

        // XP bar
        {
            bool maxed = _player.Level >= LevelThresholds.Length;
            int nextXP = maxed ? LevelThresholds[^1] : LevelThresholds[_player.Level];
            float xpFrac = maxed ? 1f : Math.Min(1f, _player.XP / (float)nextXP);
            DrawRectangle(10, sh - 95, 160, 10, Color.DarkGray);
            DrawRectangle(10, sh - 95, (int)(160f * xpFrac), 10,
                new Color((byte)100,(byte)200,(byte)100,(byte)255));
            string star = _prestigeLevel > 0 ? $"★{_prestigeLevel} " : "";
            string xpLabel = maxed ? $"{star}Lv.MAX  P to prestige" : $"{star}Lv.{_player.Level}  {_player.XP}/{nextXP} XP";
            DrawText(xpLabel, 176, sh - 96, 12,
                maxed ? new Color((byte)255,(byte)215,(byte)0,(byte)255) : Color.LightGray);
        }

        // Hunger bar
        DrawRectangle(10, sh - 72, 160, 13, Color.DarkGray);
        DrawRectangle(10, sh - 72, (int)(160f * _player.Hunger / 100f), 13,
            _player.Hunger < 25f ? Color.Red : new Color((byte)180,(byte)130,(byte)40,(byte)255));
        DrawText("FOOD", 174, sh - 72, 12, _player.Hunger < 25f ? Color.Red : Color.Gray);

        // Thirst bar
        DrawRectangle(10, sh - 55, 160, 13, Color.DarkGray);
        DrawRectangle(10, sh - 55, (int)(160f * _player.Thirst / 100f), 13,
            _player.Thirst < 25f ? Color.Red : new Color((byte)40,(byte)120,(byte)200,(byte)255));
        DrawText("H2O", 174, sh - 55, 12, _player.Thirst < 25f ? Color.Red : Color.Gray);

        // Health bar
        DrawRectangle(10, sh - 30, 200, 20, Color.DarkGray);
        DrawRectangle(10, sh - 30, (int)(200f * _player.HP / _player.MaxHP), 20, Color.Red);
        DrawText($"HP: {_player.HP}/{_player.MaxHP}", 15, sh - 28, 16, Color.White);

        // Row: AMMO | EXPL
        Color ammoCol = _player.Ammo > 0 ? Color.White : Color.Red;
        DrawText($"AMMO: {_player.Ammo}", 215, sh - 30, 16, ammoCol);
        if (_player.Explosives > 0)
            DrawText($"EXPL: {_player.Explosives}", 315, sh - 30, 16,
                new Color((byte)255,(byte)140,(byte)0,(byte)255));

        // Row: Armor | Speed | HealRate
        int statsX = 215;
        if (_player.ArmorTier > 0)
        {
            string arm = _player.ArmorTier == 3 ? "ARM:Iron"
                       : _player.ArmorTier == 2 ? "ARM:Stone"
                       : "ARM:Wood";
            Color armCol = _player.ArmorTier == 3
                ? new Color((byte)190,(byte)195,(byte)210,(byte)255)
                : _player.ArmorTier == 2
                    ? new Color((byte)160,(byte)160,(byte)180,(byte)255)
                    : new Color((byte)180,(byte)140,(byte)80,(byte)255);
            DrawText(arm, statsX, sh - 47, 14, armCol);
            statsX += MeasureText(arm, 14) + 10;
        }
        if (_player.SpeedBonus > 0)
        {
            string spd = $"SPD+{_player.SpeedBonus:0.0}";
            DrawText(spd, statsX, sh - 47, 14, new Color((byte)100,(byte)220,(byte)255,(byte)255));
            statsX += MeasureText(spd, 14) + 10;
        }
        if (_player.HealRate > 0)
            DrawText($"HP+{_player.HealRate:0.0}/s", statsX, sh - 47, 14,
                new Color((byte)100,(byte)255,(byte)150,(byte)255));

        // Day/night
        string phase = _dnc.Phase switch
        {
            DayPhase.Day     => $"Day {_dnc.NightCount + 1}  {TimeStr(_dnc.DayRemaining)}",
            DayPhase.Warning => $"NIGHT INCOMING  {TimeStr(_dnc.DayRemaining)}",
            DayPhase.Night   => $"Night {_dnc.NightCount}  {TimeStr(_dnc.NightRemaining)}",
            _                => ""
        };
        Color phaseColor = _dnc.Phase == DayPhase.Night ? Color.Orange
                         : _dnc.Phase == DayPhase.Warning ? new Color((byte)255,(byte)200,(byte)50,(byte)255)
                         : Color.White;
        DrawText(phase, sw/2 - MeasureText(phase, 20)/2, 10, 20, phaseColor);

        // Weather indicators
        int weatherY = sh/2 - 30;
        if (_fogNight)
        {
            DrawText("FOG", sw - MM_SIZE - 10, weatherY, 20,
                new Color((byte)180,(byte)180,(byte)220,(byte)200));
            weatherY -= 28;
        }
        if (_rainDay && _dnc.Phase != DayPhase.Night)
        {
            DrawText("RAIN", sw - MM_SIZE - 10, weatherY, 20,
                new Color((byte)100,(byte)145,(byte)215,(byte)200));
            weatherY -= 28;
        }
        if (_berserkNight && _dnc.Phase == DayPhase.Night)
        {
            DrawText("BERSERK!", sw - MM_SIZE - 10, weatherY, 18,
                new Color((byte)255,(byte)80,(byte)30,(byte)220));
            weatherY -= 26;
        }
        if (_blackoutNight && _dnc.Phase == DayPhase.Night)
        {
            DrawText("BLACKOUT", sw - MM_SIZE - 10, weatherY, 18,
                new Color((byte)200,(byte)200,(byte)210,(byte)180));
            weatherY -= 26;
        }
        if (_cursedNight && _dnc.Phase == DayPhase.Night)
        {
            DrawText("CURSED:MIXED", sw - MM_SIZE - 10, weatherY, 16,
                new Color((byte)200,(byte)80,(byte)220,(byte)220));
            weatherY -= 24;
        }
        if (_gorgeTimer > 0)
        {
            float gp = (MathF.Sin((float)GetTime() * 8f) + 1f) * 0.5f;
            DrawText("GORGE!", sw - MM_SIZE - 10, weatherY, 18,
                new Color((byte)255,(byte)200,(byte)60,(byte)(int)(gp * 80 + 175)));
        }

        // Kill count + death count (left of minimap)
        DrawText($"Kills: {_killCount}", sw - MM_SIZE - 100, 10, 18, Color.Orange);
        if (_deathCount > 0)
            DrawText($"Deaths: {_deathCount}", sw - MM_SIZE - 100, 30, 15,
                new Color((byte)200,(byte)80,(byte)80,(byte)255));

        // Active zombie count during night
        if (_dnc.Phase == DayPhase.Night)
            DrawText($"Zombies: {_waves.Active.Count}", sw - MM_SIZE - 110, 48, 15, Color.Orange);

        // Minimap (top-right corner)
        DrawMinimap(sw - MM_SIZE - 10, 10);

        // Inventory
        DrawText("Resources:", 10, 10, 16, Color.White);
        int row = 0;
        foreach (var (id, count) in _player.Inventory.Items)
        {
            string label = $"{Blocks.Get(id).Name}: {count}";
            DrawText(label, 10, 30 + row * 18, 15, Color.LightGray);
            row++;
        }

        // Hotbar
        int hotbarW = 9 * 44 + 8;
        int hotbarX = sw/2 - hotbarW/2;
        int hotbarY = sh - 60;
        for (int i = 0; i < 9; i++)
        {
            int bx = hotbarX + i * 44;
            bool sel = i == _player.SelectedSlot;
            DrawRectangle(bx, hotbarY, 40, 40, sel ? Color.White : Color.DarkGray);
            DrawRectangleLines(bx, hotbarY, 40, 40, sel ? Color.Yellow : Color.Gray);
            var slot = _player.HotbarBlocks[i];
            if (slot.blockId == 255)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)80,(byte)200,(byte)80,(byte)255));
                DrawText("GUN", bx+6, hotbarY+14, 12, Color.White);
            }
            else if (slot.blockId == 247)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)20,(byte)20,(byte)40,(byte)255));
                DrawText("SHDW", bx+2, hotbarY+14, 10, new Color((byte)130,(byte)150,(byte)220,(byte)255));
            }
            else if (slot.blockId == 248)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)180,(byte)200,(byte)220,(byte)255));
                DrawText("SSTD", bx+2, hotbarY+14, 10, Color.White);
            }
            else if (slot.blockId == 249)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)90,(byte)90,(byte)95,(byte)255));
                DrawText("HATC", bx+2, hotbarY+14, 10, Color.White);
            }
            else if (slot.blockId == 250)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)160,(byte)165,(byte)175,(byte)255));
                DrawText("PICK", bx+4, hotbarY+14, 10, Color.White);
            }
            else if (slot.blockId == 252)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)190,(byte)195,(byte)205,(byte)255));
                DrawText("ISWD", bx+2, hotbarY+14, 10, Color.White);
            }
            else if (slot.blockId == 253)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)139,(byte)90,(byte)40,(byte)255));
                DrawText("CLUB", bx+2, hotbarY+14, 11, Color.White);
            }
            else if (slot.blockId == 254)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)160,(byte)160,(byte)165,(byte)255));
                DrawText("SWRD", bx+2, hotbarY+14, 11, Color.White);
            }
            else if (slot.blockId == 11)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)200,(byte)80,(byte)50,(byte)255));
                DrawText("FOOD", bx+2, hotbarY+14, 11, Color.White);
            }
            else if (slot.blockId == 13)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)180,(byte)60,(byte)15,(byte)255));
                DrawText("FIRE", bx+4, hotbarY+14, 11, Color.White);
            }
            else if (slot.blockId == 16)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)100,(byte)70,(byte)10,(byte)255));
                DrawText("TRCH", bx+2, hotbarY+14, 10, new Color((byte)255,(byte)210,(byte)60,(byte)255));
            }
            else if (slot.blockId == 17)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)50,(byte)50,(byte)60,(byte)255));
                DrawText("SPIK", bx+2, hotbarY+14, 10, new Color((byte)160,(byte)160,(byte)180,(byte)255));
            }
            else if (slot.blockId == 20)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)40,(byte)40,(byte)55,(byte)255));
                DrawText("TRET", bx+2, hotbarY+14, 10, new Color((byte)100,(byte)200,(byte)100,(byte)255));
            }
            else if (slot.blockId == 21)
            {
                DrawRectangle(bx+4, hotbarY+4, 32, 32, new Color((byte)130,(byte)80,(byte)20,(byte)255));
                DrawText("CHST", bx+2, hotbarY+14, 10, new Color((byte)220,(byte)170,(byte)80,(byte)255));
            }
            else if (slot.blockId != 0)
            {
                var col = Blocks.Get(slot.blockId).Color;
                DrawRectangle(bx+4, hotbarY+4, 32, 32, col);
                string name = Blocks.Get(slot.blockId).Name;
                DrawText(name[..Math.Min(4,name.Length)], bx+2, hotbarY+26, 10, Color.White);
            }
        }

        // Context hint or controls
        bool nc  = NearCraftingTable();
        var  nearCratePos = FindNearbyCrate();
        bool ncr = nearCratePos.HasValue;
        bool nch = FindNearbyChest().HasValue;
        bool ncf = NearCampfire();

        string crateHint = "E: Open Loot Crate";
        if (nearCratePos.HasValue)
        {
            byte ct = _world.GetVoxel(nearCratePos.Value.X, nearCratePos.Value.Y, nearCratePos.Value.Z);
            crateHint = ct == 14 ? "E: Open Ammo Crate  (10-20 ammo)"
                      : ct == 15 ? "E: Open Supply Crate  (food + ammo + iron)"
                      : "E: Open Food Crate  (4-8 food)";
        }

        string hint = ncr ? crateHint
                    : nch ? "E: Open Chest  (←→ switch panel  ↑↓ select  Enter transfer)"
                    : nc  ? "E: Open Crafting Table"
                    : ncf ? "CAMPFIRE: Hunger + Thirst restoring"
                    : _player.Explosives > 0
            ? "Q: Throw Explosive  WASD move  LClick shoot/swing  RClick build  F eat  H help"
            : "WASD move  LClick shoot/mine/swing  RClick build  F eat  Space jump  H help";
        Color hintCol = (ncr || nc) ? Color.Yellow
                      : ncf         ? new Color((byte)255,(byte)150,(byte)50,(byte)255)
                      : Color.Gray;
        DrawText(hint, 10, sh - 18, 12, hintCol);

        // Level-up banner
        if (_levelUpTimer > 0)
        {
            byte alpha = (byte)(int)(Math.Min(1f, _levelUpTimer) * 255);
            int luw = MeasureText(_levelUpMsg, 26);
            DrawRectangle(sw/2 - luw/2 - 14, sh/2 + 50, luw + 28, 42,
                new Color((byte)0,(byte)0,(byte)0,(byte)(alpha/2)));
            DrawText(_levelUpMsg, sw/2 - luw/2, sh/2 + 58, 26,
                new Color((byte)255,(byte)215,(byte)0,alpha));
        }

        // Prestige confirm prompt
        if (_prestigeConfirmTimer > 0)
        {
            string pconf = "PRESTIGE! Press P again to confirm (+10 dmg, resets XP/Level)";
            DrawRectangle(sw/2 - MeasureText(pconf,14)/2 - 8, sh/2 - 52,
                MeasureText(pconf,14) + 16, 28, new Color(0,0,0,160));
            DrawText(pconf, sw/2 - MeasureText(pconf,14)/2, sh/2 - 47, 14,
                new Color((byte)255,(byte)215,(byte)0,(byte)255));
        }

        // Prestige banner
        if (_prestigeBannerTimer > 0)
        {
            byte pa = (byte)(int)(Math.Min(1f, _prestigeBannerTimer) * 255);
            string pbanner = $"PRESTIGE {_prestigeLevel}!  +10 Damage";
            int pbw = MeasureText(pbanner, 30);
            DrawRectangle(sw/2 - pbw/2 - 14, sh/2 - 220, pbw + 28, 48,
                new Color((byte)0,(byte)0,(byte)0,(byte)(pa/2)));
            DrawText(pbanner, sw/2 - pbw/2, sh/2 - 212, 30,
                new Color((byte)255,(byte)215,(byte)0,pa));
        }

        // Poisoned indicator
        if (_player.Poisoned)
            DrawText($"POISONED  {_player.PoisonTimer:0.0}s", 10, sh - 130, 14,
                new Color((byte)60,(byte)220,(byte)80,(byte)255));

        // Melee combo display
        if (_meleeCombo >= 2)
        {
            float fade = Math.Min(1f, _meleeComboTimer / 0.5f);
            string combo = $"x{_meleeCombo} COMBO!";
            DrawText(combo, sw/2 - MeasureText(combo, 26)/2, sh/2 + 22, 26,
                new Color((byte)255,(byte)(int)(120 + fade*120),(byte)0,(byte)(int)(fade*255)));
        }

        // Achievement banner (bottom-centre, distinct from top banners)
        if (_achieveBannerTimer > 0)
        {
            byte aa = (byte)(int)(Math.Min(1f, _achieveBannerTimer) * 255);
            int abw = MeasureText(_achieveBannerMsg, 20);
            DrawRectangle(sw/2 - abw/2 - 12, sh - 150, abw + 24, 34,
                new Color((byte)0,(byte)0,(byte)0,(byte)(aa/2)));
            DrawText(_achieveBannerMsg, sw/2 - abw/2, sh - 145, 20,
                new Color((byte)255,(byte)215,(byte)0,aa));
        }

        // Wave preview banner
        if (_waveBannerTimer > 0)
        {
            byte alpha = (byte)(int)(Math.Min(1f, _waveBannerTimer) * 255);
            int wbw = MeasureText(_waveBannerMsg, 22);
            DrawRectangle(sw/2 - wbw/2 - 12, sh/2 - 190, wbw + 24, 36,
                new Color((byte)0,(byte)0,(byte)0,(byte)(alpha/2)));
            DrawText(_waveBannerMsg, sw/2 - wbw/2, sh/2 - 183, 22,
                new Color((byte)255,(byte)180,(byte)0,alpha));
        }

        // Wave cleared banner
        if (_clearBannerTimer > 0)
        {
            byte alpha = (byte)(int)(Math.Min(1f, _clearBannerTimer) * 255);
            string banner = "WAVE CLEARED!  +15 Ammo  +3 Food";
            int bw = MeasureText(banner, 28);
            DrawRectangle(sw/2 - bw/2 - 12, sh/2 - 80, bw + 24, 44,
                new Color((byte)0,(byte)0,(byte)0,(byte)(alpha/2)));
            DrawText(banner, sw/2 - bw/2, sh/2 - 70, 28,
                new Color((byte)80,(byte)255,(byte)80,alpha));
        }

        // Boss warning banner
        if (_bossWarningTimer > 0)
        {
            float pulse = (MathF.Sin((float)GetTime() * 8f) + 1f) * 0.5f;
            byte alpha = (byte)(int)(Math.Min(1f, _bossWarningTimer) * 220);
            string warn = "⚠  BOSS ZOMBIE INCOMING  ⚠";
            int ww = MeasureText(warn, 26);
            DrawRectangle(sw/2 - ww/2 - 16, sh/2 - 130, ww + 32, 44,
                new Color((byte)0,(byte)0,(byte)0,(byte)160));
            DrawText(warn, sw/2 - ww/2, sh/2 - 120, 26,
                new Color((byte)255,(byte)(int)(100 + pulse*80),(byte)0,alpha));
        }

        // Invincibility overlay (pulsing cyan border)
        if (_player.Invincible)
        {
            float pulse = (MathF.Sin((float)GetTime() * 10f) + 1f) * 0.5f;
            byte ba = (byte)(int)(pulse * 100 + 30);
            DrawRectangle(0, 0, sw, 10, new Color((byte)0,(byte)200,(byte)255,ba));
            DrawRectangle(0, sh-10, sw, 10, new Color((byte)0,(byte)200,(byte)255,ba));
            DrawRectangle(0, 0, 10, sh, new Color((byte)0,(byte)200,(byte)255,ba));
            DrawRectangle(sw-10, 0, 10, sh, new Color((byte)0,(byte)200,(byte)255,ba));
            string inv = $"INVINCIBLE  {_invincibleTimer:0.0}s";
            DrawText(inv, sw/2 - MeasureText(inv, 16)/2, 14, 16,
                new Color((byte)0,(byte)220,(byte)255,(byte)255));
        }
    }

    void DrawDaySummary()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();
        float fade = Math.Min(1f, _daySummaryTimer); // fade out in last second
        byte  a    = (byte)(int)(fade * 200);

        DrawRectangle(sw/2 - 220, sh/2 - 130, 440, 260,
            new Color((byte)0,(byte)0,(byte)0,(byte)(a/2)));

        string title = $"Night {_dnc.NightCount} — Survived!";
        DrawText(title, sw/2 - MeasureText(title,32)/2, sh/2 - 110, 32,
            new Color((byte)255,(byte)200,(byte)50,a));

        int xpGained = _player.XP - _xpBeforeNight;
        DrawText($"Kills: {_nightKills}", sw/2 - 80, sh/2 - 55, 22,
            new Color((byte)255,(byte)255,(byte)255,a));
        DrawText($"XP:  +{xpGained}", sw/2 - 80, sh/2 - 26, 22,
            new Color((byte)100,(byte)220,(byte)100,a));

        if (_lastNightCleared)
            DrawText("WAVE CLEARED!", sw/2 - MeasureText("WAVE CLEARED!",20)/2, sh/2 + 8, 20,
                new Color((byte)80,(byte)255,(byte)80,a));

        string dismiss = "Space / Enter to continue";
        DrawText(dismiss, sw/2 - MeasureText(dismiss,14)/2, sh/2 + 82, 14,
            new Color((byte)120,(byte)120,(byte)120,a));
    }

    void DrawMinimap(int ox, int oy)
    {
        // Rebuild terrain cache once per second
        if (_mmDirty)
        {
            int pcx = (int)_player.Position.X, pcz = (int)_player.Position.Z;
            for (int dz = 0; dz < MM_RANGE * 2; dz++)
            for (int dx = 0; dx < MM_RANGE * 2; dx++)
            {
                int wx = pcx + dx - MM_RANGE;
                int wz = pcz + dz - MM_RANGE;
                _mmColors[dx, dz] = MinimapSurface(wx, wz);
            }
            _mmDirty = false;
        }

        // Border
        DrawRectangle(ox - 2, oy - 2, MM_SIZE + 4, MM_SIZE + 4,
            new Color((byte)0,(byte)0,(byte)0,(byte)200));
        DrawText("MAP", ox + MM_SIZE/2 - MeasureText("MAP",10)/2, oy - 13, 10, Color.DarkGray);

        // Terrain
        for (int dz = 0; dz < MM_RANGE * 2; dz++)
        for (int dx = 0; dx < MM_RANGE * 2; dx++)
            DrawRectangle(ox + dx * MM_SCALE, oy + dz * MM_SCALE,
                MM_SCALE, MM_SCALE, _mmColors[dx, dz]);

        // Zombie dots
        int pcxd = (int)_player.Position.X, pczd = (int)_player.Position.Z;
        foreach (var z in _waves.Active)
        {
            if (z.IsDead) continue;
            int zdx = (int)(z.Position.X - pcxd) + MM_RANGE;
            int zdz = (int)(z.Position.Z - pczd) + MM_RANGE;
            if (zdx < 0 || zdx >= MM_RANGE*2 || zdz < 0 || zdz >= MM_RANGE*2) continue;
            Color dot = z.IsBoss     ? Color.Magenta
                      : z.IsShaman   ? new Color((byte)180,(byte)50,(byte)255,(byte)255)
                      : z.IsBoomer   ? new Color((byte)255,(byte)140,(byte)0,(byte)255)
                      : z.IsArmoured ? new Color((byte)160,(byte)165,(byte)180,(byte)255)
                      : z.IsCrawler  ? new Color((byte)150,(byte)80,(byte)20,(byte)255)
                      : z.IsPoison   ? new Color((byte)40,(byte)200,(byte)60,(byte)255)
                      : z.IsGhost    ? new Color((byte)200,(byte)220,(byte)255,(byte)130)
                      : Color.Red;
            if (z.IsGigant)
                DrawRectangle(ox + zdx * MM_SCALE - 3, oy + zdz * MM_SCALE - 3, MM_SCALE + 4, MM_SCALE + 4,
                    new Color((byte)255,(byte)20,(byte)0,(byte)255));
            else
                DrawRectangle(ox + zdx * MM_SCALE - 1, oy + zdz * MM_SCALE - 1, 3, 3, dot);
        }

        // Player dot (always centre, white)
        DrawRectangle(ox + MM_RANGE * MM_SCALE - 2, oy + MM_RANGE * MM_SCALE - 2,
            4, 4, Color.White);
    }

    Color MinimapSurface(int x, int z)
    {
        for (int y = Math.Min(_world.SizeY - 1, 20); y >= 0; y--)
        {
            byte b = _world.GetVoxel(x, y, z);
            if (b == 0) continue;
            // Show non-solid special blocks before skipping
            if (b == 19) return new Color((byte)30,(byte)100,(byte)200,(byte)255); // water
            if (!_world.IsSolid(x, y, z)) continue;
            return b switch {
                1        => new Color((byte)120,(byte)72,(byte)0,(byte)255),
                2        => new Color((byte)90,(byte)90,(byte)90,(byte)255),
                3        => new Color((byte)80,(byte)50,(byte)20,(byte)255),
                6        => new Color((byte)34,(byte)120,(byte)34,(byte)255),
                7        => new Color((byte)160,(byte)80,(byte)20,(byte)255),
                9        => new Color((byte)180,(byte)100,(byte)40,(byte)255),
                10 or 14 or 15
                         => new Color((byte)220,(byte)160,(byte)30,(byte)255),
                13       => new Color((byte)200,(byte)80,(byte)20,(byte)255),
                21       => new Color((byte)180,(byte)110,(byte)35,(byte)255), // chest: warm honey
                18       => new Color((byte)210,(byte)180,(byte)100,(byte)255), // sand
                4 or 5 or 12
                         => new Color((byte)180,(byte)180,(byte)200,(byte)255),
                _        => new Color((byte)70,(byte)70,(byte)80,(byte)255),
            };
        }
        return new Color((byte)15,(byte)15,(byte)20,(byte)255);
    }

    static string TimeStr(float secs)
    {
        int m = (int)secs / 60, s = (int)secs % 60;
        return $"{m}:{s:D2}";
    }
}
