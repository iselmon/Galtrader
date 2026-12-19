using Galtrader.Core;
using Xunit;

namespace Galtrader.Tests;

public class GameConfigTests
{
    [Fact]
    public void DefaultsAreTheOriginalGame()
    {
        var cfg = GameConfig.Parse(new[] { "numplanets : 100" });
        Assert.Equal("normal", cfg.Difficulty);
        Assert.Equal(100, cfg.EncounterRate);
        Assert.Equal(100, cfg.ThargoidRate);
        Assert.Equal(100, cfg.PirateAggression);
        Assert.Equal(0, cfg.SafeJumps);
        Assert.Equal(1.0, cfg.EncounterScale);
    }

    [Fact]
    public void PresetSetsAllFourNumbers()
    {
        var easy = GameConfig.Parse(new[] { "difficulty : EASY" });
        Assert.Equal("easy", easy.Difficulty);
        Assert.Equal(60, easy.EncounterRate);
        Assert.Equal(50, easy.ThargoidRate);
        Assert.Equal(60, easy.PirateAggression);
        Assert.Equal(5, easy.SafeJumps);

        var hard = GameConfig.Parse(new[] { "difficulty : hard" });
        Assert.Equal(150, hard.EncounterRate);
        Assert.Equal(150, hard.ThargoidRate);
        Assert.Equal(130, hard.PirateAggression);
        Assert.Equal(0, hard.SafeJumps);
    }

    [Fact]
    public void ExplicitKeysOverrideThePresetInAnyOrder()
    {
        var cfg = GameConfig.Parse(new[]
        {
            "thargoid_rate : 0",
            "# comment",
            "difficulty : easy",
            "safe_jumps : 10",
        });
        Assert.Equal(0, cfg.ThargoidRate);
        Assert.Equal(10, cfg.SafeJumps);
        Assert.Equal(60, cfg.EncounterRate);      // from the preset
        Assert.Equal("custom", cfg.Difficulty);   // numbers differ from the preset
        Assert.Equal(0.0, cfg.ThargoidScale);
    }

    [Fact]
    public void ValuesAreClampedAndUnknownPresetIsIgnored()
    {
        var cfg = GameConfig.Parse(new[]
        {
            "difficulty : brutal",
            "encounter_rate : 9999",
            "pirate_aggression : -5",
            "safe_jumps : -3",
        });
        Assert.Equal("custom", cfg.Difficulty);
        Assert.Equal(500, cfg.EncounterRate);
        Assert.Equal(0, cfg.PirateAggression);
        Assert.Equal(0, cfg.SafeJumps);
        Assert.Equal(5.0, cfg.EncounterScale);
    }

    [Fact]
    public void ScaledThresholdKeepsTheOriginalAtOneAndClampsAtTheEnds()
    {
        // original: rnd > .7 happens 30% of the time
        Assert.Equal(.7, GameConfig.Scaled(.7, 1.0), 10);
        // half the chance: 15%, so rnd > .85
        Assert.Equal(.85, GameConfig.Scaled(.7, 0.5), 10);
        // zero chance: rnd > 1 never happens
        Assert.Equal(1.0, GameConfig.Scaled(.7, 0.0), 10);
        // a huge scale makes it certain: rnd > 0
        Assert.Equal(0.0, GameConfig.Scaled(.7, 50.0), 10);
    }
}
