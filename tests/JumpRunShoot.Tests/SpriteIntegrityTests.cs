using System;
using System.Collections.Generic;
using System.IO;
using JumpRunShoot.Engine.Themes;
using Xunit;

namespace JumpRunShoot.Tests;

public class SpriteIntegrityTests
{
    private static string FindThemesRoot()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        return Path.Combine(repoRoot, "wwwroot", "themes");
    }

    [Fact]
    public void AllMonsterAndPlayerSprites_NeverContainEmptyHorizontalSplitLineAcrossBody()
    {
        string themesRoot = FindThemesRoot();
        string[] themes = { "duke", "forest", "underwater", "space", "polar", "nature" };
        var failures = new List<string>();

        foreach (string theme in themes)
        {
            string dir = Path.Combine(themesRoot, theme);
            var files = new List<string>();
            files.AddRange(Directory.GetFiles(dir, "monster_*.png"));
            files.AddRange(Directory.GetFiles(dir, "player_*.png"));
            files.Sort(StringComparer.OrdinalIgnoreCase);

            foreach (string path in files)
            {
                string fileName = Path.GetFileName(path);

                using var fs = File.OpenRead(path);
                var sprite = EgaPngCodec.LoadPng(fs);

                int[] rowOpaque = new int[sprite.Height];
                for (int y = 0; y < sprite.Height; y++)
                {
                    int count = 0;
                    for (int x = 0; x < sprite.Width; x++)
                    {
                        if (sprite.Pixels[y * sprite.Width + x] != EgaSprite.Transparent) count++;
                    }
                    rowOpaque[y] = count;
                }

                // Check for any completely empty row that splits substantial opaque mass (>= 6 px above AND >= 6 px below)
                for (int y = 1; y < sprite.Height - 1; y++)
                {
                    if (rowOpaque[y] != 0) continue;

                    int aboveMass = 0;
                    for (int r = 0; r < y; r++) aboveMass += rowOpaque[r];
                    int belowMass = 0;
                    for (int r = y + 1; r < sprite.Height; r++) belowMass += rowOpaque[r];

                    if (aboveMass >= 6 && belowMass >= 6)
                    {
                        failures.Add($"{theme}/{fileName}: empty horizontal split line at y={y} (above={aboveMass}px, below={belowMass}px)");
                        break;
                    }
                }
            }
        }

        Assert.True(failures.Count == 0,
            "Found sprites with empty horizontal split lines:\n" + string.Join("\n", failures));
    }
}
