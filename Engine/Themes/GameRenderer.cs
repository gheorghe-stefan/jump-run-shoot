using System;
using System.Globalization;
using JumpRunShoot.Engine.Core;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.World;

namespace JumpRunShoot.Engine.Themes;

/// <summary>
/// Centralized, theme-agnostic rendering engine.
/// Executes all parallax scrolling math, animation frame selection, directional sprite flipping,
/// hit-flash tinting, item glow/bobbing, and HUD layout using any <see cref="ThemeAssetPack"/>.
/// </summary>
public static class GameRenderer
{
    public static void DrawBackground(FrameBuffer fb, ThemeAssetPack assets, Camera2D camera)
    {
        DrawParallaxLayer(fb, assets.BackgroundFar,  camera.X, 0.1f);
        DrawParallaxLayer(fb, assets.BackgroundMid,  camera.X, 0.2f);
        DrawParallaxLayer(fb, assets.BackgroundNear, camera.X, 0.5f);
    }

    private static void DrawParallaxLayer(FrameBuffer fb, EgaSprite layer, float cameraX, float parallaxSpeed)
    {
        int width = layer.Width;
        int height = layer.Height;
        if (width <= 0 || height <= 0) return;

        int scroll = (int)(cameraX * parallaxSpeed) % width;
        if (scroll < 0) scroll += width;

        int playfieldHeight = FrameBuffer.Height - 16;
        for (int py = 16; py < FrameBuffer.Height; py++)
        {
            int sy = ((py - 16) * height) / playfieldHeight;
            int srcRowOffset = sy * width;
            int dstRowOffset = py * FrameBuffer.Width;

            for (int px = 0; px < FrameBuffer.Width; px++)
            {
                int sx = (px + scroll) % width;
                byte colorIdx = layer.Pixels[srcRowOffset + sx];
                if (colorIdx != EgaSprite.Transparent)
                {
                    fb.Pixels[dstRowOffset + px] = EgaPalette.GetRgba((EgaColorIndex)colorIdx);
                }
            }
        }
    }

    private static readonly EgaSprite DoorRedSprite = BakeSecurityDoor(EgaColorIndex.BrightRed, EgaColorIndex.Red);
    private static readonly EgaSprite DoorGreenSprite = BakeSecurityDoor(EgaColorIndex.BrightGreen, EgaColorIndex.Green);
    private static readonly EgaSprite DoorBlueSprite = BakeSecurityDoor(EgaColorIndex.BrightCyan, EgaColorIndex.Blue);

    private static readonly EgaSprite[] KeycardRedSprites = BakeKeycardFrames(EgaColorIndex.BrightRed, EgaColorIndex.Red);
    private static readonly EgaSprite[] KeycardGreenSprites = BakeKeycardFrames(EgaColorIndex.BrightGreen, EgaColorIndex.Green);
    private static readonly EgaSprite[] KeycardBlueSprites = BakeKeycardFrames(EgaColorIndex.BrightCyan, EgaColorIndex.BrightBlue);

    private static readonly EgaSprite[] SmallMeteorSprites = new[]
    {
        BakeSmallMeteor(frame: 0),
        BakeSmallMeteor(frame: 1)
    };

    private static readonly EgaSprite[] LargeMeteorSprites = new[]
    {
        BakeLargeMeteor(frame: 0),
        BakeLargeMeteor(frame: 1)
    };

    private static EgaSprite BakeSmallMeteor(int frame) =>
        EgaSprite.Bake(16, 16, b =>
        {
            // Chunky jagged 16x16 EGA space rock with 1px black outline, craters & warm mineral fissures
            b.FillCircle(8, 8, 7, EgaColorIndex.Black);
            b.FillCircle(8, 8, 6, EgaColorIndex.Brown);
            b.FillCircle(7, 7, 5, EgaColorIndex.DarkGray);
            // Jagged rock silhouette bumps
            b.FillRect(4, 2, 7, 2, EgaColorIndex.Black);
            b.FillRect(5, 3, 5, 2, EgaColorIndex.LightGray);
            b.FillRect(11, 6, 3, 5, EgaColorIndex.Brown);
            b.DrawVLine(14, 6, 5, EgaColorIndex.Black);
            // Crisp craters shifting between spin frames
            int shift = frame == 0 ? 0 : 2;
            b.FillRect(4 + shift, 5, 3, 3, EgaColorIndex.Black);
            b.SetPixel(5 + shift, 6, EgaColorIndex.DarkGray);
            b.FillRect(9 - shift, 9, 3, 2, EgaColorIndex.Black);
            b.SetPixel(10 - shift, 9, EgaColorIndex.Brown);
            // Hot glowing mineral vein highlight
            b.SetPixel(6, 4, EgaColorIndex.BrightWhite);
            b.SetPixel(7 + shift, 8, EgaColorIndex.Yellow);
            b.SetPixel(8 + shift, 8, EgaColorIndex.BrightRed);
        });

    private static EgaSprite BakeLargeMeteor(int frame) =>
        EgaSprite.Bake(28, 28, b =>
        {
            // Heavy 28x28 EGA iron asteroid with 1px black outline, deep craters & molten cracks
            b.FillCircle(14, 14, 13, EgaColorIndex.Black);
            b.FillCircle(14, 14, 12, EgaColorIndex.Brown);
            b.FillCircle(13, 13, 10, EgaColorIndex.DarkGray);
            // Faceted sunlit upper-left rock ridge
            b.FillCircle(10, 9, 5, EgaColorIndex.LightGray);
            b.FillCircle(11, 10, 4, EgaColorIndex.DarkGray);
            b.DrawHLine(8, 3, 10, EgaColorIndex.LightGray);
            b.DrawHLine(7, 2, 12, EgaColorIndex.Black);
            // Deep dark craters rotating subtly per frame
            int dx = frame == 0 ? 0 : 3;
            int dy = frame == 0 ? 0 : -2;
            b.FillCircle(9 + dx, 11 + dy, 3, EgaColorIndex.Black);
            b.FillCircle(9 + dx, 11 + dy, 2, EgaColorIndex.Brown);
            b.FillCircle(18 - dx, 17 - dy, 3, EgaColorIndex.Black);
            b.FillCircle(18 - dx, 17 - dy, 2, EgaColorIndex.DarkGray);
            b.FillRect(11, 19, 4, 3, EgaColorIndex.Black);
            b.FillRect(12, 20, 2, 1, EgaColorIndex.Brown);
            // Molten orange/yellow core fracture lines
            b.DrawHLine(12, 14, 5, EgaColorIndex.BrightRed);
            b.SetPixel(13 + (frame * 2), 14, EgaColorIndex.Yellow);
            b.SetPixel(14, 13, EgaColorIndex.Yellow);
            b.SetPixel(9, 5, EgaColorIndex.BrightWhite);
        });

    public static void DrawMeteor(FrameBuffer fb, ThemeAssetPack assets, in MeteorObstacle meteor, int screenX, int screenY)
    {
        if (screenX < -44 || screenX > 324 || screenY < -44 || screenY > 204) return;
        EgaSprite[] frames = meteor.Size switch
        {
            MeteorSize.Large => assets.MeteorLarge ?? LargeMeteorSprites,
            MeteorSize.Medium => assets.MeteorMedium ?? LargeMeteorSprites,
            _ => assets.MeteorSmall ?? SmallMeteorSprites
        };
        int frameIdx = Math.Abs((int)(meteor.AnimTimer * (meteor.Size == MeteorSize.Large ? 2.5f : 4.0f))) % frames.Length;
        bool flipX = ((int)(meteor.AnimTimer * (meteor.Size == MeteorSize.Large ? 1.2f : 2.0f)) % 2) == 1;
        fb.DrawSprite(frames[frameIdx], screenX, screenY, flipX, hitFlash: meteor.HitFlashTimer > 0f);
    }

    private static EgaSprite BakeSecurityDoor(EgaColorIndex bright, EgaColorIndex dark) =>
        EgaSprite.Bake(16, 16, b =>
        {
            // Heavy armored tech-base blast door with colored laser lock strip & rivets
            b.FillRect(0, 0, 16, 16, EgaColorIndex.DarkGray);
            b.DrawRect(0, 0, 16, 16, EgaColorIndex.Black);
            // Left & right steel frame pillars
            b.FillRect(1, 1, 3, 14, EgaColorIndex.LightGray);
            b.FillRect(12, 1, 3, 14, EgaColorIndex.LightGray);
            b.DrawVLine(1, 1, 14, EgaColorIndex.BrightWhite);
            b.DrawVLine(4, 1, 14, EgaColorIndex.Black);
            b.DrawVLine(11, 1, 14, EgaColorIndex.Black);
            // Corner rivets
            b.SetPixel(2, 2, EgaColorIndex.DarkGray);
            b.SetPixel(2, 13, EgaColorIndex.DarkGray);
            b.SetPixel(13, 2, EgaColorIndex.DarkGray);
            b.SetPixel(13, 13, EgaColorIndex.DarkGray);
            // Colored security energy core in center
            b.FillRect(5, 1, 6, 14, dark);
            b.FillRect(6, 2, 4, 12, bright);
            b.DrawHLine(5, 4, 6, EgaColorIndex.Black);
            b.DrawHLine(5, 11, 6, EgaColorIndex.Black);
            // Illuminated lock emblem in middle
            b.FillRect(6, 6, 4, 4, EgaColorIndex.Black);
            b.FillRect(7, 7, 2, 2, EgaColorIndex.BrightWhite);
        });

    private static EgaSprite[] BakeKeycardFrames(EgaColorIndex bright, EgaColorIndex dark) => new[]
    {
        BakeKeycard(bright, dark, pulse: false),
        BakeKeycard(bright, dark, pulse: true)
    };

    private static EgaSprite BakeKeycard(EgaColorIndex bright, EgaColorIndex dark, bool pulse) =>
        EgaSprite.Bake(14, 14, b =>
        {
            // Crisp 12x9 retro EGA access keycard with gold smart-chip & magnetic stripe
            b.FillRect(1, 3, 12, 9, dark);
            b.FillRect(2, 4, 10, 7, bright);
            b.DrawRect(1, 3, 12, 9, EgaColorIndex.Black);
            // Magnetic stripe along top
            b.FillRect(2, 4, 10, 2, EgaColorIndex.Black);
            // Metallic smart-chip on left
            b.FillRect(3, 7, 3, 3, EgaColorIndex.Yellow);
            b.SetPixel(3, 7, EgaColorIndex.BrightWhite);
            // Security barcode lines on right
            b.DrawHLine(7, 7, 4, EgaColorIndex.BrightWhite);
            b.DrawHLine(7, 9, 3, dark);
            // Pulsing sparkle glint
            if (pulse)
            {
                b.SetPixel(11, 2, EgaColorIndex.BrightWhite);
                b.SetPixel(12, 3, EgaColorIndex.Yellow);
                b.SetPixel(2, 10, EgaColorIndex.BrightWhite);
            }
        });

    public static void DrawTile(FrameBuffer fb, ThemeAssetPack assets, TileType type, int screenX, int screenY, int col, int row)
    {
        if (screenX <= -16 || screenX >= 320 || screenY <= -16 || screenY >= 200) return;

        EgaSprite? tileSprite = type switch
        {
            TileType.Solid => assets.SolidTile,
            TileType.OneWayPlatform => assets.OneWayTileVariants[Math.Abs(col) % assets.OneWayTileVariants.Length],
            TileType.Hazard => assets.HazardTile,
            TileType.Border => assets.BorderTile,
            TileType.Ladder => assets.LadderTile,
            TileType.Crate => assets.CrateTile,
            TileType.DoorRed => DoorRedSprite,
            TileType.DoorGreen => DoorGreenSprite,
            TileType.DoorBlue => DoorBlueSprite,
            _ => null
        };

        if (tileSprite != null)
        {
            fb.DrawSprite(tileSprite, screenX, screenY);
        }
    }

    public static void DrawPlayer(FrameBuffer fb, ThemeAssetPack assets, PlayerEntity player, int screenX, int screenY)
    {
        // 1.2s I-frame damage flicker: blinks on/off every 4 frames
        if (player.InvulnerabilityTimer > 0 && ((int)(player.InvulnerabilityTimer * 20) % 2 == 0))
        {
            return;
        }

        // Subtle cyan deflector sparkle when 1-Hit Armor Pips are active
        if (player.ArmorPips > 0 && !player.HasInvulnerabilityPowerup)
        {
            int cx = screenX + 7;
            int cy = screenY + 11;
            float angle = -player.AnimTimer * 4.5f;
            int ox = (int)MathF.Round(MathF.Cos(angle) * 10.0f);
            int oy = (int)MathF.Round(MathF.Sin(angle) * 9.0f);
            fb.DrawSparkle(cx + ox, cy + oy, EgaColorIndex.BrightCyan);
            if (player.ArmorPips >= 2)
            {
                fb.DrawSparkle(cx - ox, cy - oy, EgaColorIndex.BrightWhite);
            }
        }

        // Subtle orbiting magnetic pull glints when Item Magnet / Tractor Beam is active (zero-gravity themes)
        if (player.HasItemMagnet && assets.ZeroGravity)
        {
            int cx = screenX + 7;
            int cy = screenY + 11;
            float angle = player.AnimTimer * 5.0f;
            int ox = (int)MathF.Round(MathF.Cos(angle) * 11.0f);
            int oy = (int)MathF.Round(MathF.Sin(angle) * 11.0f);
            fb.DrawSparkle(cx + ox, cy + oy, EgaColorIndex.BrightCyan);
            fb.DrawSparkle(cx - ox, cy - oy, EgaColorIndex.Yellow);
        }

        bool flipX = player.Facing == Direction.Left;

        // Nature Garden Metamorphosis animation (Caterpillar <-> Chrysalis <-> 4-color Butterfly!)
        if (player.MetamorphosisTimer > 0.0f && assets.PlayerMetamorphosis is { Length: >= 2 })
        {
            float progress = 1.0f - (player.MetamorphosisTimer / PlayerEntity.MetamorphosisDuration);
            int cx = screenX + 7;
            int cy = screenY + 12;

            EgaSprite morphSprite;
            if (player.MetamorphosisToButterfly)
            {
                if (progress < 0.35f)
                {
                    morphSprite = assets.PlayerMetamorphosis[0]; // Glowing chrysalis
                }
                else if (progress < 0.72f)
                {
                    morphSprite = assets.PlayerMetamorphosis[1]; // Cracking cocoon + colored wings bursting out
                }
                else if (assets.PlayerButterfly is { Length: >= 2 })
                {
                    int bFrame = Math.Abs((int)(player.AnimTimer * 18)) % assets.PlayerButterfly.Length;
                    morphSprite = assets.PlayerButterfly[bFrame];
                }
                else
                {
                    morphSprite = assets.PlayerMetamorphosis[1];
                }
            }
            else
            {
                if (progress < 0.35f)
                {
                    morphSprite = assets.PlayerMetamorphosis[1]; // Wings folding back in
                }
                else if (progress < 0.72f)
                {
                    morphSprite = assets.PlayerMetamorphosis[0]; // Shrinking chrysalis
                }
                else
                {
                    morphSprite = assets.PlayerIdle; // Caterpillar drops back to gravity
                }
            }

            fb.DrawSprite(morphSprite, screenX, screenY, flipX);

            // Radiant 4-color EGA metamorphosis sparkle burst (Green, Red, BrightBlue, Yellow/Orange)
            int burstR = player.MetamorphosisToButterfly
                ? 4 + (int)(progress * 14.0f)
                : 16 - (int)(progress * 12.0f);
            float spin = progress * 8.0f;
            EgaColorIndex[] colors = { EgaColorIndex.BrightGreen, EgaColorIndex.BrightRed, EgaColorIndex.BrightBlue, EgaColorIndex.Yellow };
            for (int k = 0; k < 4; k++)
            {
                float a = spin + k * (MathF.PI * 0.5f);
                int sx = cx + (int)MathF.Round(MathF.Cos(a) * burstR);
                int sy = cy + (int)MathF.Round(MathF.Sin(a) * burstR);
                fb.DrawSparkle(sx, sy, colors[k]);
            }
            return;
        }

        // Full-Health Butterfly Form (Nature Garden: vibrant 4-color flapping butterfly!)
        if (player.IsButterflyForm && assets.PlayerButterfly is { Length: >= 2 })
        {
            bool moving = MathF.Abs(player.Velocity.X) > 5.0f || MathF.Abs(player.Velocity.Y) > 5.0f;
            int flapFrame;
            int flutterBobY;
            if (player.IsSqueezingInTunnel && assets.PlayerButterfly.Length >= 3)
            {
                // Tuck wings tightly (14x13px folded frame) so Butterfly squeezes cleanly through 1-cell tunnels
                flapFrame = 2;
                flutterBobY = ((int)(player.AnimTimer * 16) % 2 == 0) ? 0 : 1;
            }
            else
            {
                int flapCadence = moving ? 14 : 9;
                flapFrame = Math.Abs((int)(player.AnimTimer * flapCadence)) % assets.PlayerButterfly.Length;
                flutterBobY = (int)MathF.Round(MathF.Sin(player.AnimTimer * 8.0f) * 1.2f);
            }
            fb.DrawSprite(assets.PlayerButterfly[flapFrame], screenX, screenY + flutterBobY, flipX);

            if (player.HasInvulnerabilityPowerup)
            {
                int playerCx = screenX + 7;
                int playerCy = screenY + 10;
                bool pulse = ((int)(player.InvulnerabilityPowerupTimer * 8) % 2 == 0);
                int auraR = 14 + (int)(MathF.Sin(player.AnimTimer * 12.0f) * 2.0f);
                fb.DrawCircle(playerCx, playerCy, auraR, pulse ? EgaColorIndex.BrightRed : EgaColorIndex.Yellow);
                fb.DrawSparkle(playerCx - auraR, playerCy, EgaColorIndex.BrightWhite);
                fb.DrawSparkle(playerCx + auraR, playerCy, EgaColorIndex.BrightWhite);
            }
            return;
        }

        if (player.IsDying && assets.PlayerDie is { Length: > 0 })
        {
            float ratio = Math.Clamp(player.DeathAnimTimer / PlayerEntity.DeathAnimDuration, 0f, 0.999f);
            int dieIdx = Math.Clamp((int)(ratio * assets.PlayerDie.Length), 0, assets.PlayerDie.Length - 1);
            fb.DrawSprite(assets.PlayerDie[dieIdx], screenX, screenY, flipX);
            return;
        }

        if (player.State == PlayerState.Climbing)
        {
            // Dedicated descending ladder animation when available (Duke), else rear-view climb frames
            // (and head-down flip for Nature Caterpillar!). Animation freezes cleanly when stopped.
            EgaSprite[] climbSet = (player.IsClimbingDown && assets.PlayerClimbDown is { Length: > 0 })
                ? assets.PlayerClimbDown
                : assets.PlayerClimb;
            int climbFrame = Math.Abs((int)(player.ClimbAnimTimer * 5.5f)) % climbSet.Length;
            bool flipY = assets.LowProfileGroundPlayer && player.IsClimbingDown && assets.PlayerClimbDown == null;
            fb.DrawSprite(climbSet[climbFrame], screenX, screenY, flipX: false, hitFlash: false, flipY: flipY);
            return;
        }

        EgaSprite sprite;

        if (player.IsCrouching && assets.PlayerCrouch is { Length: >= 2 })
        {
            if (player.ShootAnimTimer > 0.0f && assets.PlayerCrouchShoot != null)
            {
                sprite = assets.PlayerCrouchShoot;
            }
            else if (player.CrouchTimer < PlayerEntity.CrouchTransitionDuration)
            {
                sprite = assets.PlayerCrouch[0];
            }
            else if (assets.PlayerCrouch.Length >= 3 && player.IsGrounded && MathF.Abs(player.Velocity.X) > 5.0f)
            {
                // Smooth crouched crawl cadence (6.5 fps instead of jittery 9 fps)
                int phase = Math.Abs((int)(player.CrouchWalkAnimTimer * 6.5f)) % 2;
                sprite = assets.PlayerCrouch[1 + phase];
            }
            else
            {
                sprite = assets.PlayerCrouch[1];
            }
        }
        else if (player.ShootAnimTimer > 0.0f && assets.PlayerShoot != null)
        {
            sprite = assets.PlayerShoot;
        }
        else if (player.State == PlayerState.Walking || player.State == PlayerState.Running)
        {
            // Continuous WalkAnimPhase accumulator prevents frame-teleport jitter when switching walk <-> sprint!
            int phase = Math.Abs((int)player.WalkAnimPhase) % assets.PlayerWalk.Length;
            sprite = assets.PlayerWalk[phase];
        }
        else if (player.State == PlayerState.Jumping || player.State == PlayerState.Falling)
        {
            sprite = assets.PlayerJump;
        }
        else
        {
            sprite = assets.PlayerIdle;
        }

        fb.DrawSprite(sprite, screenX, screenY, flipX);

        // Radiant forcefield shield aura while invulnerability powerup is active
        if (player.HasInvulnerabilityPowerup)
        {
            int playerCx = screenX + 7;
            int playerCy = screenY + 10;
            bool pulse = ((int)(player.InvulnerabilityPowerupTimer * 8) % 2 == 0);
            int auraR = 14 + (int)(MathF.Sin(player.AnimTimer * 12.0f) * 2.0f);
            fb.DrawCircle(playerCx, playerCy, auraR, pulse ? EgaColorIndex.BrightRed : EgaColorIndex.Yellow);
            fb.DrawSparkle(playerCx - auraR, playerCy, EgaColorIndex.BrightWhite);
            fb.DrawSparkle(playerCx + auraR, playerCy, EgaColorIndex.BrightWhite);
        }
    }

    public static void DrawProjectile(FrameBuffer fb, ThemeAssetPack assets, in Projectile projectile, int screenX, int screenY)
    {
        if (screenX < -16 || screenX > 320 || screenY < -16 || screenY > 200) return;

        if (projectile.IsBossShot)
        {
            // Distinct glowing unblockable boss energy / fireballs per theme
            bool pulse = ((int)(projectile.Lifetime * 18.0f) % 2 == 0);
            bool isForest = assets.Name.Contains("Forest", StringComparison.OrdinalIgnoreCase);
            bool isCoolPalette = assets.ZeroGravity;
            EgaColorIndex outerCol = isCoolPalette
                ? (pulse ? EgaColorIndex.BrightCyan : EgaColorIndex.BrightMagenta)
                : (pulse ? EgaColorIndex.BrightRed : EgaColorIndex.Yellow);
            EgaColorIndex coreCol = pulse ? EgaColorIndex.BrightWhite : EgaColorIndex.Yellow;

            int cx = screenX + 3;
            int cy = screenY + 3;

            if (isForest)
            {
                // Blazing Dragon Fireball with trailing flickering flame tail!
                float speed = MathF.Sqrt(projectile.Velocity.X * projectile.Velocity.X + projectile.Velocity.Y * projectile.Velocity.Y);
                float tx = speed > 1f ? (-projectile.Velocity.X / speed) : 1f;
                float ty = speed > 1f ? (-projectile.Velocity.Y / speed) : 0f;
                for (int k = 3; k >= 1; k--)
                {
                    int ex = cx + (int)MathF.Round(tx * k * 2.5f);
                    int ey = cy + (int)MathF.Round(ty * k * 2.5f);
                    fb.FillCircle(ex, ey, Math.Max(1, 4 - k), k == 3 ? EgaColorIndex.Red : (pulse ? EgaColorIndex.BrightRed : EgaColorIndex.Yellow));
                }
            }

            fb.FillCircle(cx, cy, 4, EgaColorIndex.Black);
            fb.FillCircle(cx, cy, 3, outerCol);
            fb.FillRect(cx - 1, cy - 1, 3, 3, coreCol);
            return;
        }

        if (projectile.FromPlayer && projectile.IsMegaShot)
        {
            // Tier 4 Space Shmup Mega Piercing Plasma Cannon Orb!
            bool pulse = ((int)(projectile.Lifetime * 22.0f) % 2 == 0);
            int cx = screenX + 4;
            int cy = screenY + 2;
            // Blazing cyan/white ion wake tail
            for (int k = 1; k <= 8; k++)
            {
                int tx = cx - k * 2;
                fb.FillRect(tx, cy - (k <= 4 ? 1 : 0), 2, k <= 4 ? 3 : 1,
                    k <= 3 ? EgaColorIndex.BrightCyan : (k <= 6 ? EgaColorIndex.Cyan : EgaColorIndex.Blue));
            }
            fb.FillCircle(cx, cy, 5, EgaColorIndex.Black);
            fb.FillCircle(cx, cy, 4, pulse ? EgaColorIndex.BrightCyan : EgaColorIndex.Yellow);
            fb.FillCircle(cx, cy, 2, EgaColorIndex.BrightWhite);
            return;
        }

        bool isCeilingShot = !projectile.FromPlayer
            && assets.CeilingProjectile != null
            && MathF.Abs(projectile.Velocity.X) < 0.01f
            && projectile.Velocity.Y > 0;

        EgaSprite sprite = projectile.FromPlayer
            ? assets.PlayerProjectile
            : (isCeilingShot ? assets.CeilingProjectile! : assets.MonsterProjectile);
        bool flipX = projectile.Velocity.X < 0;
        fb.DrawSprite(sprite, screenX, screenY, flipX);

        if (projectile.FromPlayer && projectile.Piercing)
        {
            // Glowing cyan/white 2x-damage plasma energy trail along the reverse velocity vector (handles diagonal spread shots cleanly!)
            float speed = MathF.Sqrt(projectile.Velocity.X * projectile.Velocity.X + projectile.Velocity.Y * projectile.Velocity.Y);
            float tx = speed > 1.0f ? (-projectile.Velocity.X / speed) : (flipX ? 1.0f : -1.0f);
            float ty = speed > 1.0f ? (-projectile.Velocity.Y / speed) : 0.0f;
            int ox = screenX + 3;
            int oy = screenY + 1;
            for (int k = 1; k <= 6; k++)
            {
                int px = ox + (int)MathF.Round(tx * k);
                int py = oy + (int)MathF.Round(ty * k);
                fb.SetPixel(px, py, k <= 3 ? EgaColorIndex.BrightWhite : EgaColorIndex.BrightCyan);
                if (k == 5)
                {
                    fb.SetPixel(px, py - 1, EgaColorIndex.BrightCyan);
                    fb.SetPixel(px, py + 1, EgaColorIndex.BrightCyan);
                }
            }
        }
    }

    public static void DrawMonster(FrameBuffer fb, ThemeAssetPack assets, MonsterEntity monster, int screenX, int screenY)
    {
        if (screenX < -48 || screenX > 324 || screenY < -48 || screenY > 204) return;

        bool hitFlash = monster.HitFlashTimer > 0;
        bool flipX = assets.MonstersFaceLeftNatively
            ? (monster.Facing == Direction.Right)
            : (monster.Facing == Direction.Left);

        EgaSprite[] frames = monster.Type switch
        {
            MonsterType.PatrolDroid => assets.PatrolDroid,
            MonsterType.HoverDrone => assets.HoverDrone,
            MonsterType.CeilingTurret => assets.CeilingTurret,
            MonsterType.MechaHound => assets.MechaHound,
            MonsterType.HeavyGuard => assets.HeavyGuard,
            _ => assets.PatrolDroid
        };

        // Smooth retro arcade cadences (2-frame sprites animate smoothly at 3.5..6.5 fps instead of strobing at 14 fps;
        // 4-frame sprites scale proportionally, staggered by monster.Id so neighbors don't sync-flicker!)
        float baseCadence = monster.Type switch
        {
            MonsterType.HoverDrone => 6.5f,
            MonsterType.MechaHound => 6.5f,
            MonsterType.PatrolDroid => 5.0f,
            MonsterType.HeavyGuard => 4.0f,
            _ => 3.5f
        };
        float cadence = frames.Length >= 4 ? baseCadence * 1.45f : baseCadence;
        float staggeredTime = monster.AnimTimer + (monster.Id * 0.37f);

        int frameIdx = Math.Abs((int)(staggeredTime * cadence)) % frames.Length;
        int hoverBobY = monster.Type == MonsterType.HoverDrone
            ? (int)MathF.Round(MathF.Sin(staggeredTime * 5.0f) * 1.5f)
            : (assets.ZeroGravity && monster.Type != MonsterType.CeilingTurret
                ? (int)MathF.Round(MathF.Sin(staggeredTime * 4.0f) * 1.2f)
                : 0);
        fb.DrawSprite(frames[frameIdx], screenX, screenY + hoverBobY, flipX, hitFlash);
    }

    public static void DrawBoss(FrameBuffer fb, ThemeAssetPack assets, BossEntity boss, Camera2D camera)
    {
        if (!boss.IsActive || assets.BossSprites is not { Length: >= 2 }) return;

        // 1. Pulsing vertical right-edge energy barrier blocking rightward bypass until the boss is defeated.
        // Only drawn in open horizontal endless mode; Maze Boss Hangars are already enclosed by solid fortress walls.
        if (!boss.IsInMazeChamber)
        {
            int barrierX = camera.WorldToScreenX(boss.RightBarrierX);
            if (barrierX >= -4 && barrierX < FrameBuffer.Width + 4)
            {
                int topY = 16;
                int botY = Math.Min(FrameBuffer.Height - 1, camera.WorldToScreenY(boss.FloorY));
                bool pulse = ((int)(boss.AnimTimer * 10.0f) % 2 == 0);
                EgaColorIndex edgeCol = assets.ZeroGravity
                    ? (pulse ? EgaColorIndex.BrightCyan : EgaColorIndex.BrightMagenta)
                    : (pulse ? EgaColorIndex.BrightRed : EgaColorIndex.Yellow);
                EgaColorIndex coreCol = pulse ? EgaColorIndex.BrightWhite : EgaColorIndex.Yellow;

                fb.FillRect(barrierX - 1, topY, 4, Math.Max(0, botY - topY), EgaColorIndex.Black);
                fb.DrawVLine(barrierX, topY, Math.Max(0, botY - topY), edgeCol);
                fb.DrawVLine(barrierX + 1, topY, Math.Max(0, botY - topY), coreCol);
                for (int y = topY + ((int)(boss.AnimTimer * 40.0f) % 12); y < botY; y += 12)
                {
                    fb.DrawSparkle(barrierX, y, EgaColorIndex.BrightWhite);
                }
            }
        }

        // 2. Boss sprite (natively faces left; flips right automatically when player crosses behind its back!)
        int sx = camera.WorldToScreenX(boss.Position.X);
        int sy = camera.WorldToScreenY(boss.Position.Y);
        if (sx < -boss.Width - 24 || sx > FrameBuffer.Width + 24 || sy < -boss.Height - 24 || sy > FrameBuffer.Height + 24)
        {
            return;
        }

        bool isAttacking = boss.TelegraphTimer > 0f || boss.AttackAnimTimer > 0f;
        int frameIdx;
        if (isAttacking && assets.BossSprites.Length >= 4)
        {
            frameIdx = 3; // Dedicated roaring fire-breath / cannon-blazing attack pose
        }
        else if (assets.BossSprites.Length >= 3)
        {
            // Smooth 4-beat ping-pong cycle (0 -> 1 -> 2 -> 1) for wing flaps, swimming tail, and heavy mech stomp
            int[] pingPong = { 0, 1, 2, 1 };
            frameIdx = pingPong[Math.Abs((int)(boss.AnimTimer * 5.5f)) % pingPong.Length];
        }
        else
        {
            frameIdx = isAttacking ? 1 : (Math.Abs((int)(boss.AnimTimer * 4.5f)) % assets.BossSprites.Length);
        }

        bool flipX = boss.Facing == Direction.Right;
        bool hitFlash = boss.HitFlashTimer > 0f || (boss.TelegraphTimer > 0f && ((int)(boss.TelegraphTimer * 24.0f) % 2 == 0));
        fb.DrawSprite(assets.BossSprites[frameIdx], sx, sy, flipX: flipX, hitFlash: hitFlash);

        // 3. Live themed attack animation effects (e.g. roaring Dragon fire breath stream, hydro rings, plasma bursts)
        if (isAttacking)
        {
            bool isForest = assets.Name.Contains("Forest", StringComparison.OrdinalIgnoreCase);
            bool isUnderwater = assets.Name.Contains("Underwater", StringComparison.OrdinalIgnoreCase);
            bool isSpace = assets.Name.Contains("Space", StringComparison.OrdinalIgnoreCase);
            int dir = flipX ? 1 : -1;
            var muzzle = boss.GetCurrentMuzzlePosition();
            int mouthX = camera.WorldToScreenX(muzzle.X);
            int mouthY = camera.WorldToScreenY(muzzle.Y);
            bool flicker = ((int)(boss.AnimTimer * 24.0f) % 2 == 0);

            if (isForest)
            {
                // Surging Dragon Fire-Breath Flame Stream shooting forward from exact roaring jaws!
                for (int step = 0; step < 5; step++)
                {
                    int fx = mouthX + dir * (4 + step * 7);
                    int fy = mouthY + (int)MathF.Round(MathF.Sin(boss.AnimTimer * 22.0f + step * 1.1f) * (2.0f + step));
                    int r = 6 - step / 2;
                    fb.FillCircle(fx, fy, r + 1, EgaColorIndex.Black);
                    fb.FillCircle(fx, fy, r, (step >= 3 || !flicker) ? EgaColorIndex.BrightRed : EgaColorIndex.Yellow);
                    if (step < 3 && r > 2)
                    {
                        fb.FillCircle(fx, fy, r - 2, step == 0 ? EgaColorIndex.BrightWhite : EgaColorIndex.Yellow);
                    }
                }
            }
            else if (isUnderwater)
            {
                // Expanding Hydro-Sonic Whale Shockwave Rings right at maw
                int ringR = 6 + (int)(MathF.Abs(MathF.Sin(boss.AnimTimer * 18.0f)) * 10.0f);
                fb.DrawCircle(mouthX + dir * 2, mouthY, ringR, flicker ? EgaColorIndex.BrightCyan : EgaColorIndex.BrightWhite);
                if (ringR > 3) fb.DrawCircle(mouthX + dir * 2, mouthY, ringR - 3, EgaColorIndex.Cyan);
            }
            else if (isSpace)
            {
                // Blazing Mothership Plasma Charge Starburst right at bow cannon tip
                int blastR = 7 + (flicker ? 3 : 0);
                fb.FillCircle(mouthX, mouthY, blastR, EgaColorIndex.BrightCyan);
                fb.FillCircle(mouthX, mouthY, blastR - 3, EgaColorIndex.BrightWhite);
                fb.DrawSparkle(mouthX + dir * (blastR + 3), mouthY, EgaColorIndex.BrightMagenta);
            }
            else
            {
                // Duke Mecha-Robot Twin Cannon Muzzle Cross-Flashes right at arm cannon barrels
                int flashR = flicker ? 9 : 6;
                fb.DrawHLine(mouthX - flashR, mouthY, flashR * 2, EgaColorIndex.Yellow);
                fb.DrawVLine(mouthX, mouthY - flashR, flashR * 2, EgaColorIndex.BrightRed);
                fb.FillCircle(mouthX, mouthY, 3, EgaColorIndex.BrightWhite);
            }
        }
    }

    /// <summary>
    /// Renders the temporary Stage Boss HP bar along the bottom edge of the screen
    /// ONLY while fighting an active boss on screen.
    /// </summary>
    public static void DrawBossHealthBar(FrameBuffer fb, ThemeAssetPack assets, BossEntity boss)
    {
        if (!boss.IsActive || !boss.IsEngagedOnScreen || boss.MaxHealth <= 0) return;

        const int barBoxX = 8;
        const int barBoxY = 183;
        const int barBoxW = 304;
        const int barBoxH = 15;

        fb.DrawBeveledBox(barBoxX, barBoxY, barBoxW, barBoxH,
            EgaColorIndex.Black, EgaColorIndex.BrightRed, EgaColorIndex.Red);

        string label = string.IsNullOrEmpty(assets.BossDisplayName)
            ? $"S{boss.Stage} BOSS"
            : $"S{boss.Stage} {assets.BossDisplayName}";
        if (label.Length > 13) label = label.Substring(0, 13);
        fb.DrawText(barBoxX + 4, barBoxY + 4, label, EgaColorIndex.Yellow);

        string hpText = $"{boss.Health}/{boss.MaxHealth}";
        int hpTextW = hpText.Length * 8 + 4;
        int meterX = barBoxX + 4 + label.Length * 8 + 4;
        int meterW = Math.Max(36, (barBoxX + barBoxW - 4 - hpTextW) - meterX);
        int meterY = barBoxY + 4;
        int meterH = 7;

        fb.FillRect(meterX, meterY, meterW, meterH, EgaColorIndex.DarkGray);
        fb.DrawRect(meterX, meterY, meterW, meterH, EgaColorIndex.Black);

        float ratio = Math.Clamp((float)boss.Health / boss.MaxHealth, 0.0f, 1.0f);
        int fillW = (int)MathF.Ceiling(ratio * (meterW - 2));
        if (boss.Health > 0 && fillW < 1) fillW = 1;
        if (fillW > 0)
        {
            EgaColorIndex fillCol = ratio > 0.5f
                ? EgaColorIndex.BrightRed
                : (ratio > 0.25f ? EgaColorIndex.Yellow : EgaColorIndex.BrightMagenta);
            fb.FillRect(meterX + 1, meterY + 1, fillW, meterH - 2, fillCol);
            fb.DrawHLine(meterX + 1, meterY + 1, fillW, EgaColorIndex.BrightWhite);
        }

        fb.DrawText(barBoxX + barBoxW - hpText.Length * 8 - 4, barBoxY + 4, hpText, EgaColorIndex.BrightWhite);
    }

    private static void DrawCrateBreakEffect(
        FrameBuffer fb,
        bool zeroGravity,
        bool isPolar,
        bool isForest,
        bool isUnderwater,
        bool isSpace,
        int screenX,
        int screenY,
        int cx,
        int cy,
        float t)
    {
        EgaColorIndex primary = isPolar ? EgaColorIndex.BrightWhite
            : isForest ? EgaColorIndex.Brown
            : isUnderwater ? EgaColorIndex.BrightCyan
            : isSpace ? EgaColorIndex.BrightCyan
            : EgaColorIndex.LightGray;

        EgaColorIndex accent = isPolar ? EgaColorIndex.BrightCyan
            : isForest ? EgaColorIndex.Yellow
            : isUnderwater ? EgaColorIndex.Cyan
            : isSpace ? EgaColorIndex.BrightMagenta
            : EgaColorIndex.Yellow;

        EgaColorIndex shade = isPolar ? EgaColorIndex.Cyan
            : isForest ? EgaColorIndex.DarkGray
            : isUnderwater ? EgaColorIndex.Blue
            : isSpace ? EgaColorIndex.BrightWhite
            : EgaColorIndex.DarkGray;

        // Phase 1: Brief crisp shatter flash + diagonal crack lines across the 16x16 box
        if (t < 0.22f)
        {
            fb.DrawRect(screenX + 1, screenY + 1, 14, 14, EgaColorIndex.BrightWhite);
            fb.DrawHLine(screenX + 2, cy, 12, EgaColorIndex.Black);
            fb.DrawVLine(cx, screenY + 2, 12, EgaColorIndex.Black);
            fb.DrawSparkle(cx, cy, accent);
        }

        // Phase 2: 4 tumbling quadrant box chunks flying outward (arching downward with gravity, drifting cleanly in zero-G)
        int[] dirX = { -1, 1, -1, 1 };
        int[] dirY = { -1, -1, 1, 1 };
        float gravArc = zeroGravity ? 0.0f : (26.0f * t * t);
        int chunkSize = t < 0.55f ? 5 : 3;

        for (int q = 0; q < 4; q++)
        {
            float spreadX = dirX[q] * (3.0f + 16.0f * t);
            float spreadY = dirY[q] * (3.0f + 10.0f * t) - (zeroGravity ? 0.0f : 6.0f * t) + gravArc;
            int qx = cx + (int)spreadX - chunkSize / 2;
            int qy = cy + (int)spreadY - chunkSize / 2;

            EgaColorIndex fill = (q % 2 == 0) ? primary : accent;
            fb.FillRect(qx, qy, chunkSize, chunkSize, fill);
            fb.DrawRect(qx, qy, chunkSize, chunkSize, EgaColorIndex.Black);
        }

        // Phase 3: Small crisp splinter / snow / spark shards radiating outward
        if (t < 0.85f)
        {
            for (int k = 0; k < 6; k++)
            {
                float angle = k * (MathF.Tau / 6.0f) + 0.35f;
                float dist = 4.0f + 22.0f * t;
                int sx = cx + (int)(MathF.Cos(angle) * dist);
                int sy = cy + (int)(MathF.Sin(angle) * dist + gravArc * 0.8f);
                EgaColorIndex shardCol = (k % 3 == 0) ? EgaColorIndex.BrightWhite : ((k % 2 == 0) ? accent : shade);
                fb.FillRect(sx, sy, 2, 2, shardCol);
            }
        }
    }

    public static void DrawDeathEffect(FrameBuffer fb, ThemeAssetPack assets, in DeathEffect effect, int screenX, int screenY)
    {
        if (screenX < -32 || screenX > 320 || screenY < -32 || screenY > 200) return;

        int cx = screenX + (int)(effect.Width * 0.5f);
        int cy = screenY + (int)(effect.Height * 0.5f);
        float t = Math.Clamp(effect.Timer / Math.Max(0.01f, effect.Duration), 0.0f, 1.0f);

        bool isUnderwater = assets.Name.Contains("Underwater", StringComparison.OrdinalIgnoreCase);
        bool isSpace = assets.Name.Contains("Space", StringComparison.OrdinalIgnoreCase);
        bool isForest = assets.Name.Contains("Forest", StringComparison.OrdinalIgnoreCase);
        bool isPolar = assets.Name.Contains("Polar", StringComparison.OrdinalIgnoreCase);
        bool isNature = assets.Name.Contains("Nature", StringComparison.OrdinalIgnoreCase);

        if (effect.IsCrateBreak)
        {
            DrawCrateBreakEffect(fb, assets.ZeroGravity, isPolar, isForest || isNature, isUnderwater, isSpace, screenX, screenY, cx, cy, t);
            return;
        }

        bool isLarge = effect.MonsterType == MonsterType.HeavyGuard;
        bool isWide = effect.MonsterType == MonsterType.MechaHound;

        if (isSpace)
        {
            // === Space Invaders: Expanding arcade vector shockwave ring, neon starburst & flying pixel debris ===
            if (t < 0.28f)
            {
                // Radiant cross starburst & central core flash
                int starR = 2 + (int)((t / 0.28f) * (isLarge ? 18 : 10));
                fb.DrawHLine(cx - starR, cy, starR * 2 + 1, EgaColorIndex.BrightWhite);
                fb.DrawVLine(cx, cy - starR, starR * 2 + 1, EgaColorIndex.BrightWhite);
                fb.DrawHLine(cx - starR / 2, cy - 1, starR + 1, EgaColorIndex.BrightCyan);
                fb.DrawHLine(cx - starR / 2, cy + 1, starR + 1, EgaColorIndex.BrightCyan);
                fb.DrawSparkle(cx, cy, EgaColorIndex.Yellow);
            }

            // Expanding Circular Vector Shockwave Ring
            if (t >= 0.08f && t <= 0.85f)
            {
                float prog = (t - 0.08f) / 0.77f;
                int maxR = isLarge ? 22 : (isWide ? 15 : 12);
                int ringR = (int)(maxR * MathF.Sin(prog * MathF.PI * 0.5f));
                if (ringR > 1)
                {
                    EgaColorIndex ringCol = prog < 0.4f ? EgaColorIndex.BrightCyan : (prog < 0.7f ? EgaColorIndex.BrightMagenta : EgaColorIndex.Blue);
                    fb.DrawCircle(cx, cy, ringR, ringCol);
                }
            }

            // Flying Spacecraft Shrapnel & Pixel Vectors in 8 radial trajectories
            int particleCount = isLarge ? 16 : 8;
            for (int k = 0; k < particleCount; k++)
            {
                float angle = k * (MathF.Tau / particleCount);
                float speed = 35.0f + (k % 4) * 14.0f;
                float px = cx + MathF.Cos(angle) * speed * t;
                float py = cy + MathF.Sin(angle) * speed * t;
                int ipx = (int)px;
                int ipy = (int)py;

                if (t < 0.60f)
                {
                    EgaColorIndex pCol = (k % 3 == 0) ? EgaColorIndex.BrightWhite : ((k % 2 == 0) ? EgaColorIndex.BrightGreen : EgaColorIndex.Yellow);
                    fb.FillRect(ipx - 1, ipy - 1, 2, 2, pCol);
                    fb.SetPixel(ipx, ipy, EgaColorIndex.Black);
                }
                else
                {
                    fb.DrawSparkle(ipx, ipy, (k % 2 == 0) ? EgaColorIndex.BrightCyan : EgaColorIndex.BrightMagenta);
                }
            }
        }
        else if (isUnderwater)
        {
            // === Underwater: Cavitation flash ring, buoyant rising bubbles & aquatic pop ===
            if (t < 0.22f)
            {
                int rCav = 2 + (int)((t / 0.22f) * (isLarge ? 16 : 10));
                fb.DrawCircle(cx, cy, rCav, EgaColorIndex.BrightCyan);
                if (rCav > 2) fb.DrawCircle(cx, cy, rCav - 1, EgaColorIndex.BrightWhite);
            }

            int count = isLarge ? 14 : 9;
            for (int k = 0; k < count; k++)
            {
                float angle = k * (MathF.Tau / count);
                float speed = 24.0f + (k % 3) * 12.0f;
                float bx = cx + MathF.Cos(angle) * speed * t * (1.0f - 0.4f * t) + MathF.Sin(t * 14.0f + k) * 3.0f;
                float by = cy + MathF.Sin(angle) * speed * 0.35f * t - (50.0f + (k % 4) * 12.0f) * t;
                int ibx = (int)bx;
                int iby = (int)by;

                if (t < 0.72f)
                {
                    if (k % 3 == 0)
                    {
                        fb.DrawRect(ibx - 1, iby - 1, 3, 3, EgaColorIndex.Cyan);
                        fb.SetPixel(ibx, iby - 1, EgaColorIndex.BrightWhite);
                        fb.SetPixel(ibx, iby, EgaColorIndex.BrightCyan);
                    }
                    else
                    {
                        fb.SetPixel(ibx, iby, EgaColorIndex.BrightCyan);
                        fb.SetPixel(ibx, iby - 1, EgaColorIndex.BrightWhite);
                    }
                }
                else
                {
                    fb.DrawSparkle(ibx, iby, EgaColorIndex.BrightCyan);
                }
            }
        }
        else if (isForest)
        {
            // === Forest: Magical enchanted woodland smoke puffs, fluttering leaves & spores ===
            if (t < 0.60f)
            {
                float puffProg = t / 0.60f;
                int maxR = isLarge ? 14 : 8;
                int rPuff = (int)(maxR * MathF.Sin(puffProg * MathF.PI));
                if (rPuff > 0)
                {
                    EgaColorIndex puffColor = puffProg < 0.35f ? EgaColorIndex.BrightGreen : (puffProg < 0.7f ? EgaColorIndex.Green : EgaColorIndex.DarkGray);
                    fb.FillCircle(cx, cy, rPuff, puffColor);
                    if (rPuff > 2) fb.FillCircle(cx - 3, cy - 2, rPuff - 2, puffProg < 0.35f ? EgaColorIndex.BrightWhite : EgaColorIndex.LightGray);
                    if (rPuff > 3) fb.FillCircle(cx + 3, cy + 1, rPuff - 3, puffProg < 0.4f ? EgaColorIndex.Yellow : EgaColorIndex.Brown);
                }
            }

            int leafCount = isLarge ? 14 : 8;
            for (int k = 0; k < leafCount; k++)
            {
                float angle = k * (MathF.Tau / leafCount);
                float speed = 36.0f + (k % 3) * 14.0f;
                float lx = cx + MathF.Cos(angle) * speed * t + MathF.Sin(t * 12.0f + k) * 4.0f;
                float ly = cy + MathF.Sin(angle) * speed * 0.6f * t + 24.0f * t;
                int ilx = (int)lx;
                int ily = (int)ly;

                if (k % 2 == 0)
                {
                    fb.SetPixel(ilx, ily, EgaColorIndex.BrightGreen);
                    fb.SetPixel(ilx + 1, ily, EgaColorIndex.Green);
                    fb.SetPixel(ilx, ily + 1, EgaColorIndex.DarkGray);
                }
                else
                {
                    fb.DrawSparkle(ilx, ily, EgaColorIndex.Yellow);
                }
            }
        }
        else if (isNature)
        {
            // === Nature Garden: Bright fluttering meadow leaves, red/yellow flower petals & sunny pollen sparkles ===
            if (t < 0.45f)
            {
                float puffProg = t / 0.45f;
                int maxR = isLarge ? 12 : 7;
                int rPuff = (int)(maxR * MathF.Sin(puffProg * MathF.PI));
                if (rPuff > 0)
                {
                    fb.FillCircle(cx, cy, rPuff, EgaColorIndex.BrightGreen);
                    if (rPuff > 2) fb.FillCircle(cx, cy, rPuff - 2, EgaColorIndex.Yellow);
                    if (rPuff > 1) fb.DrawCircle(cx, cy, rPuff, EgaColorIndex.Green);
                }
            }

            int petalCount = isLarge ? 14 : 9;
            for (int k = 0; k < petalCount; k++)
            {
                float angle = k * (MathF.Tau / petalCount) + 0.2f;
                float speed = 34.0f + (k % 3) * 12.0f;
                float px = cx + MathF.Cos(angle) * speed * t + MathF.Sin(t * 14.0f + k) * 3.5f;
                float py = cy + MathF.Sin(angle) * speed * 0.55f * t + 18.0f * t;
                int ipx = (int)px;
                int ipy = (int)py;

                if (k % 3 == 0)
                {
                    fb.SetPixel(ipx, ipy, EgaColorIndex.BrightGreen);
                    fb.SetPixel(ipx + 1, ipy, EgaColorIndex.Green);
                    fb.SetPixel(ipx, ipy + 1, EgaColorIndex.Black);
                }
                else if (k % 3 == 1)
                {
                    fb.FillRect(ipx, ipy, 2, 2, (k % 2 == 0) ? EgaColorIndex.BrightRed : EgaColorIndex.Yellow);
                }
                else
                {
                    fb.DrawSparkle(ipx, ipy, EgaColorIndex.Yellow);
                }
            }
        }
        else if (isPolar)
        {
            // === Polar Adventure: Fluffy snow puff explosion & sparkling snowflakes ===
            if (t < 0.58f)
            {
                float puffProg = t / 0.58f;
                int maxR = isLarge ? 14 : 9;
                int rPuff = (int)(maxR * MathF.Sin(puffProg * MathF.PI));
                if (rPuff > 0)
                {
                    fb.FillCircle(cx, cy, rPuff, EgaColorIndex.BrightCyan);
                    if (rPuff > 2) fb.FillCircle(cx - 2, cy - 1, rPuff - 2, EgaColorIndex.BrightWhite);
                    if (rPuff > 1) fb.DrawCircle(cx, cy, rPuff, EgaColorIndex.Black);
                }
            }

            int flakeCount = isLarge ? 14 : 8;
            for (int k = 0; k < flakeCount; k++)
            {
                float angle = k * (MathF.Tau / flakeCount);
                float speed = 34.0f + (k % 3) * 14.0f;
                float fx = cx + MathF.Cos(angle) * speed * t;
                float fy = cy + MathF.Sin(angle) * speed * 0.65f * t + 26.0f * t;
                int ifx = (int)fx;
                int ify = (int)fy;

                if (k % 2 == 0)
                {
                    fb.DrawSparkle(ifx, ify, EgaColorIndex.BrightWhite);
                    fb.SetPixel(ifx, ify, EgaColorIndex.BrightCyan);
                }
                else
                {
                    fb.DrawSparkle(ifx, ify, EgaColorIndex.BrightCyan);
                    fb.SetPixel(ifx, ify, EgaColorIndex.BrightWhite);
                }
            }
        }
        else
        {
            // === Duke 1 Classic: Multi-stage retro mechanical explosion & ballistic shrapnel ===
            if (t < 0.22f)
            {
                int starR = 2 + (int)((t / 0.22f) * (isLarge ? 12 : 7));
                fb.DrawHLine(cx - starR, cy, starR * 2 + 1, EgaColorIndex.BrightWhite);
                fb.DrawVLine(cx, cy - starR, starR * 2 + 1, EgaColorIndex.BrightWhite);
                fb.DrawHLine(cx - starR / 2, cy - 1, starR + 1, EgaColorIndex.Yellow);
                fb.DrawHLine(cx - starR / 2, cy + 1, starR + 1, EgaColorIndex.Yellow);
            }

            if (t >= 0.06f && t <= 0.65f)
            {
                float blastProg = (t - 0.06f) / 0.59f;
                int maxBlastR = isLarge ? 16 : (isWide ? 11 : 9);
                int rBlast = (int)(maxBlastR * MathF.Sin(blastProg * MathF.PI));
                if (rBlast > 0)
                {
                    fb.FillCircle(cx, cy, rBlast, blastProg < 0.4f ? EgaColorIndex.BrightRed : EgaColorIndex.Red);
                    if (rBlast > 2) fb.FillCircle(cx, cy, rBlast - 2, blastProg < 0.4f ? EgaColorIndex.Yellow : EgaColorIndex.BrightRed);
                    if (rBlast > 4) fb.FillCircle(cx, cy, rBlast - 4, EgaColorIndex.BrightWhite);
                    if (blastProg > 0.5f && rBlast > 1)
                    {
                        fb.DrawCircle(cx, cy, rBlast, EgaColorIndex.DarkGray);
                    }
                }
            }

            int sparkCount = isLarge ? 14 : 8;
            for (int k = 0; k < sparkCount; k++)
            {
                float angle = k * (MathF.Tau / sparkCount) + 0.25f;
                float speed = 42.0f + (k % 4) * 14.0f;
                float sx = cx + MathF.Cos(angle) * speed * t;
                float sy = cy + MathF.Sin(angle) * speed * t + 0.5f * 130.0f * t * t;
                int isx = (int)sx;
                int isy = (int)sy;

                EgaColorIndex col = t < 0.4f ? EgaColorIndex.BrightWhite : (t < 0.7f ? EgaColorIndex.Yellow : (t < 0.88f ? EgaColorIndex.BrightRed : EgaColorIndex.DarkGray));
                fb.SetPixel(isx, isy, col);
                if (isLarge || (k % 2 == 0)) fb.SetPixel(isx + 1, isy, col);
            }
        }
    }

    public static void DrawPickup(FrameBuffer fb, ThemeAssetPack assets, in PickupItem pickup, int screenX, int screenY)
    {
        if (screenX < -16 || screenX > 320 || screenY < -16 || screenY > 200) return;

        // Shared item glow/glint animation cycle across all themes
        int glintFrame = Math.Abs((int)(pickup.AnimTimer * 5)) % 2;
        // Subtle 1px vertical hover bob for collectible items
        int bobOffset = ((int)(pickup.AnimTimer * 4) % 2 == 0) ? 0 : -1;

        EgaSprite sprite = pickup.Type switch
        {
            PickupType.BlueGem => assets.BlueGem[glintFrame % assets.BlueGem.Length],
            PickupType.RedRuby => assets.RedRuby[glintFrame % assets.RedRuby.Length],
            PickupType.GoldCartridge => assets.GoldCartridge[glintFrame % assets.GoldCartridge.Length],
            PickupType.MedKit => assets.MedKit[glintFrame % assets.MedKit.Length],
            PickupType.RapidFire => assets.RapidFireBadge,
            PickupType.HighJumpBoots => assets.ZeroGravity ? (assets.ItemMagnetBadge ?? assets.HighJumpBadge) : assets.HighJumpBadge,
            PickupType.ItemMagnet => assets.ItemMagnetBadge ?? assets.HighJumpBadge,
            PickupType.SpeedDash => assets.PiercingPlasmaBadge ?? assets.SpeedDashBadge,
            PickupType.Invulnerability => assets.InvulnerabilityBadge,
            PickupType.PiercingPlasma => assets.PiercingPlasmaBadge ?? assets.SpeedDashBadge,
            PickupType.SpreadShot => assets.SpreadShotBadge ?? assets.RapidFireBadge,
            PickupType.KeycardRed => KeycardRedSprites[glintFrame],
            PickupType.KeycardGreen => KeycardGreenSprites[glintFrame],
            PickupType.KeycardBlue => KeycardBlueSprites[glintFrame],
            _ => assets.BlueGem[0]
        };

        fb.DrawSprite(sprite, screenX, screenY + bobOffset);
    }

    /// <summary>
    /// Draws a visible powerup preview right inside a shootable crate so players can see from outside
    /// which boxes hide powerups before shooting them open.
    /// </summary>
    public static void DrawCrateLootOverlay(
        FrameBuffer fb,
        ThemeAssetPack assets,
        PickupType lootType,
        int crateScreenX,
        int crateScreenY,
        float animTimer)
    {
        if (crateScreenX < -16 || crateScreenX > 320 || crateScreenY < -16 || crateScreenY > 200) return;

        int glintFrame = Math.Abs((int)(animTimer * 5)) % 2;
        EgaSprite sprite = lootType switch
        {
            PickupType.GoldCartridge => assets.GoldCartridge[glintFrame % assets.GoldCartridge.Length],
            PickupType.MedKit => assets.MedKit[glintFrame % assets.MedKit.Length],
            PickupType.RapidFire => assets.RapidFireBadge,
            PickupType.HighJumpBoots => assets.ZeroGravity ? (assets.ItemMagnetBadge ?? assets.HighJumpBadge) : assets.HighJumpBadge,
            PickupType.ItemMagnet => assets.ItemMagnetBadge ?? assets.HighJumpBadge,
            PickupType.SpeedDash => assets.PiercingPlasmaBadge ?? assets.SpeedDashBadge,
            PickupType.Invulnerability => assets.InvulnerabilityBadge,
            PickupType.PiercingPlasma => assets.PiercingPlasmaBadge ?? assets.SpeedDashBadge,
            PickupType.SpreadShot => assets.SpreadShotBadge ?? assets.RapidFireBadge,
            _ => assets.BlueGem[0]
        };

        // Crisp 1px pulsing highlight border + dark inner cutout so the powerup reads clearly inside the crate
        bool pulse = ((int)(animTimer * 6) % 2 == 0);
        fb.DrawRect(crateScreenX + 1, crateScreenY + 1, 14, 14, pulse ? EgaColorIndex.Yellow : EgaColorIndex.BrightWhite);
        fb.FillRect(crateScreenX + 2, crateScreenY + 2, 12, 12, EgaColorIndex.Black);
        fb.DrawSprite(sprite, crateScreenX + (16 - sprite.Width) / 2, crateScreenY + (16 - sprite.Height) / 2);
    }

    public static string FormatInvulnerabilityCounterText(float seconds, bool minimized)
    {
        string formatted = MathF.Max(0.0f, seconds).ToString("0.0", CultureInfo.InvariantCulture);
        return minimized ? $"{formatted}s" : $"SHIELD {formatted}s";
    }

    public static (int X, int Y, int Width, int Height) GetInvulnerabilityCounterRect(
        float seconds,
        bool hasActiveNotification,
        int notificationRightEdge)
    {
        string shieldText = FormatInvulnerabilityCounterText(seconds, minimized: hasActiveNotification);
        int textW = shieldText.Length * 8;
        int boxW = 18 + textW + 3;
        int counterX = 316 - boxW;
        // Minimize to right side when a notification is active; drop cleanly to y=36 if wide banner reaches it
        int counterY = (hasActiveNotification && notificationRightEdge >= counterX - 2) ? 36 : 20;
        return (counterX, counterY, boxW, 14);
    }

    public static void DrawHud(
        FrameBuffer fb,
        ThemeAssetPack assets,
        PlayerEntity player,
        string seed,
        int fps,
        bool hasActiveNotification = false,
        int notificationRightEdge = 0)
    {
        // Top status console (320x16)
        fb.FillRect(0, 0, 320, 16, EgaColorIndex.LightGray);
        fb.DrawRect(0, 0, 320, 16, EgaColorIndex.Black);
        fb.DrawHLine(1, 1, 318, EgaColorIndex.BrightWhite);

        // SCORE Display (widened to 106px so all 6 digits fit cleanly inside the inset box)
        fb.FillRect(4, 2, 106, 12, EgaColorIndex.Black);
        fb.DrawRect(4, 2, 106, 12, EgaColorIndex.DarkGray);
        fb.DrawText(6, 4, "SCORE:", EgaColorIndex.Yellow);
        fb.DrawInt(56, 4, player.Score, 6, EgaColorIndex.BrightWhite);

        // HEALTH Display: 8 vertical bars + up to 2 Cyan 1-Hit Armor Pips + thin Charge progress bar along bottom edge
        int hpBoxW = player.ArmorPips > 0 ? 105 : 98;
        fb.FillRect(114, 2, hpBoxW, 12, EgaColorIndex.Black);
        fb.DrawRect(114, 2, hpBoxW, 12, EgaColorIndex.DarkGray);
        fb.DrawText(117, 4, "HP:", EgaColorIndex.BrightRed);
        for (int i = 0; i < PlayerEntity.MaxHealth; i++)
        {
            int cellX = 142 + i * 8;
            if (i < player.Health)
            {
                fb.FillRect(cellX, 4, 6, 7, EgaColorIndex.BrightGreen);
                fb.DrawRect(cellX, 4, 6, 7, EgaColorIndex.Black);
                fb.DrawHLine(cellX + 1, 5, 4, EgaColorIndex.BrightWhite);
            }
            else
            {
                fb.DrawRect(cellX, 4, 6, 7, EgaColorIndex.Red);
            }
        }
        // 1-Hit Armor Deflector Pips (bright cyan mini-shield bars right next to HP)
        for (int a = 0; a < player.ArmorPips; a++)
        {
            int ax = 207 + a * 5;
            fb.FillRect(ax, 4, 4, 7, EgaColorIndex.BrightCyan);
            fb.DrawRect(ax, 4, 4, 7, EgaColorIndex.Blue);
            fb.SetPixel(ax + 1, 5, EgaColorIndex.BrightWhite);
        }
        // Subtle 1px Energy Charge progress strip along bottom of HP bar (10 steps -> +1 HP / 5s Shield!)
        if (player.EnergyCharge > 0)
        {
            int fillW = Math.Clamp((player.EnergyCharge * 64) / PlayerEntity.EnergyChargeTarget, 2, 64);
            fb.DrawHLine(142, 12, fillW, EgaColorIndex.Yellow);
        }

        // Active Powerup Badges (using theme's static badge sprites)
        int badgeX = player.ArmorPips > 0 ? 222 : 218;
        if (player.HasRapidFire)
        {
            fb.DrawSprite(assets.RapidFireBadge, badgeX, 1);
            badgeX += 15;
        }
        if (player.HasHighJumpBoots && !assets.ZeroGravity)
        {
            fb.DrawSprite(assets.HighJumpBadge, badgeX, 1);
            badgeX += 15;
        }
        if (player.HasItemMagnet && assets.ZeroGravity)
        {
            fb.DrawSprite(assets.ItemMagnetBadge ?? assets.HighJumpBadge, badgeX, 1);
            badgeX += 15;
        }
        if (player.HasPiercingPlasma)
        {
            fb.DrawSprite(assets.PiercingPlasmaBadge ?? assets.SpeedDashBadge, badgeX, 1);
            badgeX += 15;
        }
        if (player.HasSpreadShot)
        {
            fb.DrawSprite(assets.SpreadShotBadge ?? assets.RapidFireBadge, badgeX, 1);
            badgeX += 15;
        }
        if (player.HasInvulnerabilityPowerup)
        {
            fb.DrawSprite(assets.InvulnerabilityBadge, badgeX, 1);
            badgeX += 15;
        }
        if (player.ScreenNukeCharges > 0 && badgeX <= 296)
        {
            var nukeSpr = assets.GoldCartridge[0];
            fb.DrawSprite(nukeSpr, badgeX, 1);
            fb.DrawText(badgeX + 13, 4, $"{player.ScreenNukeCharges}", EgaColorIndex.Yellow);
            badgeX += 22;
        }

        string cheatStatus = "";
        if (player.IsGodMode) cheatStatus += "G";
        if (player.IsFlying && !assets.ZeroGravity && !player.IsButterflyForm) cheatStatus += "F";
        if (player.IsNoClip) cheatStatus += "N";
        if (!string.IsNullOrEmpty(cheatStatus))
        {
            fb.DrawText(badgeX, 4, $"[{cheatStatus}]", EgaColorIndex.Yellow);
        }

        // Temporary Invulnerability HUD elements: red hue and on-screen countdown timer
        if (player.HasInvulnerabilityPowerup)
        {
            bool pulse = ((int)(player.InvulnerabilityPowerupTimer * 6) % 2 == 0);
            EgaColorIndex hueColor = pulse ? EgaColorIndex.BrightRed : EgaColorIndex.Red;

            // Crisp 2px pulsing red viewport frame (solid EGA lines, no dithered corner blocks)
            fb.DrawRect(0, 16, 320, 184, hueColor);
            fb.DrawRect(1, 17, 318, 182, pulse ? EgaColorIndex.Red : EgaColorIndex.DarkGray);

            // Cumulative counter display on the right (minimizes cleanly to the right side when a notification banner is visible)
            string shieldText = FormatInvulnerabilityCounterText(player.InvulnerabilityPowerupTimer, minimized: hasActiveNotification);
            var (counterX, counterY, boxW, boxH) = GetInvulnerabilityCounterRect(
                player.InvulnerabilityPowerupTimer, hasActiveNotification, notificationRightEdge);
            fb.DrawBeveledBox(counterX, counterY, boxW, boxH, EgaColorIndex.Black, EgaColorIndex.BrightRed, EgaColorIndex.Red);
            fb.DrawSprite(assets.InvulnerabilityBadge, counterX + 1, counterY);
            EgaColorIndex textCol = player.InvulnerabilityPowerupTimer > 3.0f
                ? EgaColorIndex.BrightRed
                : (pulse ? EgaColorIndex.Yellow : EgaColorIndex.BrightWhite);
            fb.DrawText(counterX + 17, counterY + 3, shieldText, textCol);
        }
    }

    /// <summary>
    /// Compact retro EGA stage & 3-keycard HUD strip (top-left below status console) shown in Maze Mode.
    /// Zero minimap — just clean Stage # and Red/Green/Blue keycard indicators.
    /// </summary>
    public static void DrawMazeStageHud(FrameBuffer fb, PlayerEntity player, int stageNumber, bool hasActiveNotification)
    {
        int hudY = hasActiveNotification ? 36 : 19;
        string stgText = $"S{Math.Max(1, stageNumber)}";
        int boxW = stgText.Length * 8 + 44;
        fb.DrawBeveledBox(4, hudY, boxW, 13, EgaColorIndex.Black, EgaColorIndex.LightGray, EgaColorIndex.DarkGray);
        fb.DrawText(7, hudY + 3, stgText, EgaColorIndex.Yellow);

        int kx = 7 + stgText.Length * 8 + 3;
        void DrawKeySlot(int x, bool owned, EgaColorIndex bright, EgaColorIndex dark)
        {
            if (owned)
            {
                fb.FillRect(x, hudY + 2, 10, 8, bright);
                fb.DrawRect(x, hudY + 2, 10, 8, EgaColorIndex.Black);
                fb.DrawHLine(x + 1, hudY + 3, 8, EgaColorIndex.Black);
                fb.FillRect(x + 2, hudY + 5, 2, 2, EgaColorIndex.Yellow);
                fb.DrawHLine(x + 5, hudY + 6, 3, EgaColorIndex.BrightWhite);
            }
            else
            {
                fb.FillRect(x, hudY + 2, 10, 8, EgaColorIndex.Black);
                fb.DrawRect(x, hudY + 2, 10, 8, dark);
                fb.SetPixel(x + 2, hudY + 5, EgaColorIndex.DarkGray);
            }
        }

        DrawKeySlot(kx, player.HasRedKeycard, EgaColorIndex.BrightRed, EgaColorIndex.Red);
        DrawKeySlot(kx + 12, player.HasGreenKeycard, EgaColorIndex.BrightGreen, EgaColorIndex.Green);
        DrawKeySlot(kx + 24, player.HasBlueKeycard, EgaColorIndex.BrightCyan, EgaColorIndex.Blue);
    }

    /// <summary>
    /// Compact retro EGA Stage, Composable Weapon Tier (W1..W4), and Boss-wave progress strip
    /// rendered in Space Invaders horizontal arcade shmup mode.
    /// </summary>
    public static void DrawSpaceShmupHud(
        FrameBuffer fb,
        PlayerEntity player,
        int stageNumber,
        float stageProgress,
        bool bossSpawned,
        bool hasActiveNotification)
    {
        int hudY = hasActiveNotification ? 36 : 19;
        string stgText = $"S{Math.Max(1, stageNumber)}";
        int tier = Math.Clamp(player.SpaceWeaponTier, 1, PlayerEntity.MaxSpaceWeaponTier);
        if (player.HasSpreadShot && tier < 3) tier = 3;

        const int boxW = 112;
        fb.DrawBeveledBox(4, hudY, boxW, 13, EgaColorIndex.Black, EgaColorIndex.BrightCyan, EgaColorIndex.Blue);
        fb.DrawText(7, hudY + 3, stgText, EgaColorIndex.Yellow);

        // Weapon level pips (1..4)
        int wx = 7 + stgText.Length * 8 + 4;
        fb.DrawText(wx, hudY + 3, "W", EgaColorIndex.BrightCyan);
        int pipX = wx + 9;
        for (int t = 1; t <= PlayerEntity.MaxSpaceWeaponTier; t++)
        {
            EgaColorIndex col = t <= tier
                ? (t == 4 ? EgaColorIndex.BrightMagenta : (t == 3 ? EgaColorIndex.Yellow : EgaColorIndex.BrightCyan))
                : EgaColorIndex.DarkGray;
            fb.FillRect(pipX + (t - 1) * 6, hudY + 3, 5, 7, col);
            fb.DrawRect(pipX + (t - 1) * 6, hudY + 3, 5, 7, EgaColorIndex.Black);
        }

        // Mini stage progress bar to Boss encounter
        int barX = pipX + 27;
        int barW = 42;
        fb.FillRect(barX, hudY + 4, barW, 5, EgaColorIndex.Black);
        fb.DrawRect(barX, hudY + 4, barW, 5, bossSpawned ? EgaColorIndex.BrightRed : EgaColorIndex.DarkGray);
        int fillW = bossSpawned ? (barW - 2) : (int)MathF.Round(Math.Clamp(stageProgress, 0f, 1f) * (barW - 2));
        if (fillW > 0)
        {
            EgaColorIndex fillCol = bossSpawned ? EgaColorIndex.BrightRed : EgaColorIndex.BrightGreen;
            fb.FillRect(barX + 1, hudY + 5, fillW, 3, fillCol);
        }
    }

    /// <summary>
    /// Returns true for major combat/mobility/shield powerups shown on the TAB Mini-Map
    /// (excluding ordinary score/charge/armor/heal bonuses).
    /// </summary>
    public static bool IsMinimapPowerup(PickupType type) => type is
        PickupType.RapidFire or
        PickupType.HighJumpBoots or
        PickupType.ItemMagnet or
        PickupType.PiercingPlasma or
        PickupType.SpeedDash or
        PickupType.SpreadShot or
        PickupType.Invulnerability;

    /// <summary>
    /// Renders the crisp 16-color EGA full-stage Mini-Map overlay (toggled via TAB on staged themes).
    /// Shows live fortress walls, ladders, platforms, Boss Hangar, uncollected colored keycards,
    /// locked colored doors, major powerups, and the pulsing player position.
    /// </summary>
    public static void DrawMazeMinimap(
        FrameBuffer fb,
        MazeStageState maze,
        TileGrid grid,
        PlayerEntity player,
        float pulseTimer)
    {
        const int boxX = 4;
        const int boxY = 18;
        const int boxW = 312;
        const int boxH = 178;

        fb.DrawBeveledBox(boxX, boxY, boxW, boxH,
            EgaPalette.GetRgba(EgaColorIndex.Black),
            EgaPalette.GetRgba(EgaColorIndex.BrightCyan),
            EgaPalette.GetRgba(EgaColorIndex.Blue));

        string title = $"STAGE {maze.StageNumber} MAP";
        fb.DrawText(boxX + 6, boxY + 4, title, EgaColorIndex.Yellow);
        const string closeHint = "[TAB] CLOSE";
        fb.DrawText(boxX + boxW - closeHint.Length * 8 - 6, boxY + 4, closeHint, EgaColorIndex.BrightCyan);

        // Interior map canvas: 304 x 128 px (fits up to 152x64 tiles at exact 2x2 px/tile)
        const int mapAreaX = 8;
        const int mapAreaY = 33;
        const int mapAreaW = 304;
        const int mapAreaH = 128;

        fb.FillRect(mapAreaX, mapAreaY, mapAreaW, mapAreaH, EgaColorIndex.Black);
        fb.DrawRect(mapAreaX - 1, mapAreaY - 1, mapAreaW + 2, mapAreaH + 2, EgaColorIndex.DarkGray);

        int scale = Math.Max(1, Math.Min(mapAreaW / Math.Max(1, maze.WidthTiles), mapAreaH / Math.Max(1, maze.HeightTiles)));
        int drawW = maze.WidthTiles * scale;
        int drawH = maze.HeightTiles * scale;
        int originX = mapAreaX + (mapAreaW - drawW) / 2;
        int originY = mapAreaY + (mapAreaH - drawH) / 2;

        // 1. Background pass: non-solid geometry (platforms, ladders, crates, and active colored security doors)
        for (int r = 0; r < maze.HeightTiles; r++)
        {
            int py = originY + r * scale;
            for (int c = 0; c < maze.WidthTiles; c++)
            {
                TileType t = grid.GetTile(c, r);
                if (t == TileType.Empty || t is TileType.Solid or TileType.Border) continue;
                int px = originX + c * scale;

                switch (t)
                {
                    case TileType.OneWayPlatform:
                        fb.DrawHLine(px, py, scale, EgaColorIndex.Blue);
                        break;
                    case TileType.Ladder:
                        fb.DrawVLine(px, py, scale, EgaColorIndex.Brown);
                        break;
                    case TileType.Crate:
                        fb.FillRect(px, py, scale, scale, EgaColorIndex.LightGray);
                        break;
                    case TileType.DoorRed:
                        fb.FillRect(Math.Max(mapAreaX, px - 1), py, scale + 2, scale, EgaColorIndex.BrightRed);
                        break;
                    case TileType.DoorGreen:
                        fb.FillRect(Math.Max(mapAreaX, px - 1), py, scale + 2, scale, EgaColorIndex.BrightGreen);
                        break;
                    case TileType.DoorBlue:
                        fb.FillRect(Math.Max(mapAreaX, px - 1), py, scale + 2, scale, EgaColorIndex.BrightCyan);
                        break;
                }
            }
        }

        // 2. Boss Hangar outline + "B" emblem
        var ch = maze.BossChamber;
        int bx = originX + ch.LeftCol * scale;
        int by = originY + ch.TopRow * scale;
        int bw = (ch.RightCol - ch.LeftCol + 1) * scale;
        int bh = (ch.FloorRow - ch.TopRow + 1) * scale;
        fb.DrawRect(bx, by, bw, bh, EgaColorIndex.Red);
        if (!maze.BossDefeated && bw >= 10 && bh >= 10)
        {
            fb.DrawText(bx + (bw - 8) / 2, by + (bh - 8) / 2, "B", EgaColorIndex.BrightRed);
        }

        int ts = PhysicsConstants.TileSize;
        bool blink = ((int)(pulseTimer * 5.0f) % 2 == 0);

        // 3. Uncollected major Powerups (strictly drawn strictly inside their tile before solid walls/floors!)
        for (int i = 0; i < maze.PickupSpawns.Count; i++)
        {
            var sp = maze.PickupSpawns[i];
            if (sp.Collected || !IsMinimapPowerup(sp.Type)) continue;

            int tc = Math.Clamp((int)MathF.Floor((sp.Position.X + PickupItem.Width * 0.5f) / ts), 0, maze.WidthTiles - 1);
            int tr = Math.Clamp((int)MathF.Floor((sp.Position.Y + PickupItem.Height * 0.5f) / ts), 0, maze.HeightTiles - 1);
            int px = originX + tc * scale;
            int py = originY + tr * scale;
            EgaColorIndex pCol = sp.Type == PickupType.Invulnerability
                ? EgaColorIndex.BrightMagenta
                : EgaColorIndex.Yellow;

            fb.FillRect(px, py, scale, scale, pCol);
            if (scale >= 2 && blink)
            {
                fb.SetPixel(px, py, EgaColorIndex.BrightWhite);
            }
        }

        // 4. Uncollected Colored Keycards (drawn BEFORE solid walls/floors so floors beneath keys are NEVER hidden!)
        for (int i = 0; i < maze.PickupSpawns.Count; i++)
        {
            var sp = maze.PickupSpawns[i];
            if (sp.Collected) continue;

            EgaColorIndex? keyCol = sp.Type switch
            {
                PickupType.KeycardRed => EgaColorIndex.BrightRed,
                PickupType.KeycardGreen => EgaColorIndex.BrightGreen,
                PickupType.KeycardBlue => EgaColorIndex.BrightCyan,
                _ => null
            };
            if (!keyCol.HasValue) continue;

            int tc = Math.Clamp((int)MathF.Floor((sp.Position.X + PickupItem.Width * 0.5f) / ts), 0, maze.WidthTiles - 1);
            int tr = Math.Clamp((int)MathF.Floor((sp.Position.Y + PickupItem.Height * 0.5f) / ts), 0, maze.HeightTiles - 1);
            int kx = originX + tc * scale;
            int ky = originY + tr * scale;
            fb.FillRect(kx, ky, scale, scale, keyCol.Value);
            if (scale >= 2 && blink)
            {
                fb.SetPixel(kx, ky, EgaColorIndex.BrightWhite);
            }
        }

        // 5. PRIORITY PASS: Draw all Solid & Border walls/floors/ceilings ON TOP of keys/powerups
        // so floors and ceilings always remain 100% solid and never look open beneath a key!
        for (int r = 0; r < maze.HeightTiles; r++)
        {
            int py = originY + r * scale;
            for (int c = 0; c < maze.WidthTiles; c++)
            {
                TileType t = grid.GetTile(c, r);
                if (t is TileType.Solid or TileType.Border)
                {
                    int px = originX + c * scale;
                    fb.FillRect(px, py, scale, scale, EgaColorIndex.DarkGray);
                }
            }
        }

        // 6. Current Player Position (prominent pulsing bright crosshair, clipped to avoid hiding floors)
        var pBox = player.BoundingBox;
        int playerTc = Math.Clamp((int)MathF.Floor((pBox.X + pBox.Width * 0.5f) / ts), 0, maze.WidthTiles - 1);
        int playerTr = Math.Clamp((int)MathF.Floor((pBox.Y + pBox.Height * 0.5f) / ts), 0, maze.HeightTiles - 1);
        int playerMapX = originX + playerTc * scale;
        int playerMapY = originY + playerTr * scale;
        EgaColorIndex playerOuter = blink ? EgaColorIndex.BrightWhite : EgaColorIndex.Yellow;
        EgaColorIndex playerInner = blink ? EgaColorIndex.Yellow : EgaColorIndex.BrightWhite;

        fb.FillRect(playerMapX - 1, playerMapY - 1, scale + 2, scale + 2, playerOuter);
        fb.FillRect(playerMapX, playerMapY, scale, scale, playerInner);

        // 6. Compact 2-row Legend
        int legY1 = 166;
        int legY2 = 179;

        fb.FillRect(10, legY1 + 1, 5, 5, EgaColorIndex.BrightWhite);
        fb.DrawText(17, legY1, "YOU", EgaColorIndex.BrightWhite);

        fb.FillRect(52, legY1 + 1, 5, 5, EgaColorIndex.BrightRed);
        fb.DrawText(59, legY1, "RED", EgaColorIndex.BrightRed);

        fb.FillRect(94, legY1 + 1, 5, 5, EgaColorIndex.BrightGreen);
        fb.DrawText(101, legY1, "GRN", EgaColorIndex.BrightGreen);

        fb.FillRect(136, legY1 + 1, 5, 5, EgaColorIndex.BrightCyan);
        fb.DrawText(143, legY1, "BLU", EgaColorIndex.BrightCyan);

        fb.DrawText(180, legY1, "(KEYS+DOORS)", EgaColorIndex.LightGray);

        fb.FillRect(10, legY2 + 1, 5, 5, EgaColorIndex.Yellow);
        fb.SetPixel(12, legY2 + 3, EgaColorIndex.BrightWhite);
        fb.DrawText(17, legY2, "POWERUP", EgaColorIndex.Yellow);

        fb.FillRect(84, legY2 + 1, 5, 5, EgaColorIndex.BrightMagenta);
        fb.SetPixel(86, legY2 + 3, EgaColorIndex.BrightWhite);
        fb.DrawText(91, legY2, "SHIELD", EgaColorIndex.BrightMagenta);

        fb.DrawRect(150, legY2, 9, 8, EgaColorIndex.Red);
        fb.DrawText(162, legY2, "BOSS", EgaColorIndex.BrightRed);

        string keysOwned = $"KEYS:{(player.HasRedKeycard ? "R" : "-")}{(player.HasGreenKeycard ? "G" : "-")}{(player.HasBlueKeycard ? "B" : "-")}";
        fb.DrawText(boxX + boxW - keysOwned.Length * 8 - 8, legY2, keysOwned, EgaColorIndex.BrightWhite);
    }

    /// <summary>
    /// Renders an expanding twin-ring retro EGA shockwave pulse when collecting a Tier-3 EMP / Nova Relic.
    /// </summary>
    public static void DrawShockwave(FrameBuffer fb, Camera2D camera, Vector2f origin, float timer, float duration)
    {
        if (timer <= 0f || duration <= 0f) return;
        float progress = Math.Clamp(1.0f - (timer / duration), 0f, 1f);
        int cx = camera.WorldToScreenX(origin.X);
        int cy = camera.WorldToScreenY(origin.Y);
        int outerR = Math.Max(4, (int)MathF.Round(progress * 155f));
        int innerR = Math.Max(2, outerR - 10);

        EgaColorIndex outerCol = progress < 0.4f ? EgaColorIndex.BrightWhite : (progress < 0.75f ? EgaColorIndex.Yellow : EgaColorIndex.BrightCyan);
        EgaColorIndex innerCol = progress < 0.5f ? EgaColorIndex.Yellow : EgaColorIndex.BrightRed;

        fb.DrawCircle(cx, cy, outerR, outerCol);
        if (innerR > 4) fb.DrawCircle(cx, cy, innerR, innerCol);
    }
}
