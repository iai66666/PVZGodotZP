using System.Text.Json;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r26 card identity: pure-C# CardCatalog/CardIdentity. Plant cards come from plants.json
/// (Actor-backed); EXPLODE_O_NUT and other non-Actor cards come from cards.json with
/// explicit reanim/image art, localized name/tooltip keys and no price (Cost=null,
/// ShowPrice=false, RechargeTicks=0). Card ids are the only references level data uses.
/// </summary>
public class CardIdentityR26Tests
{
    [Fact]
    public void EmbeddedCatalog_BuildsEveryPlantCardFromPlantsJson()
    {
        var data = GameDataLoader.LoadEmbedded();
        var catalog = CardCatalog.LoadEmbedded(data);

        Assert.Equal(data.Plants.Count + 1, catalog.Count);
        Assert.Equal(catalog.Count, catalog.All.Count);
        foreach (var plant in data.Plants)
        {
            Assert.True(catalog.TryGet(plant.Id, out var id), $"plant card {plant.Id} missing");
            Assert.Equal(plant.Id.ToUpperInvariant(), id.Id);
            Assert.Equal(plant.Id, id.DisplayNameKey);
            Assert.Equal(plant.Id + "_TOOLTIP", id.TooltipKey);
            Assert.Equal(plant.Cost, id.Cost);
            Assert.True(id.ShowPrice);
            Assert.True(id.HasPrice);
            Assert.Equal(plant.RechargeTicks, id.RechargeTicks);
            Assert.True(id.IsPlant);
            Assert.Equal(plant.SeedIndex, id.SeedIndex);
            Assert.Equal(plant.ActorId, id.ActorId);
            Assert.Equal(CardArtKind.Actor, id.ArtKind);
            Assert.Equal(string.IsNullOrEmpty(plant.ActorId), !id.IsActorBacked);
            Assert.Equal("plants.json", id.Source);
            Assert.Equal(1f, id.ArtScaleX);
            Assert.Equal(1f, id.ArtScaleY);
            Assert.Equal(0f, id.AnimTime);
            Assert.Equal(CardTint.White, id.ArtTint);
        }
        // 1-10 conveyor pool: all seven are ordinary actor-backed plants.
        foreach (var cardId in new[] { "PEASHOOTER", "CHERRY_BOMB", "WALL_NUT", "REPEATER", "SNOW_PEA", "CHOMPER", "POTATO_MINE" })
        {
            Assert.True(catalog.TryGet(cardId, out var id), $"1-10 pool card {cardId} missing");
            Assert.True(id.IsPlant);
            Assert.True(id.IsActorBacked);
            Assert.Equal(CardArtKind.Actor, id.ArtKind);
            Assert.False(string.IsNullOrEmpty(id.ActorId));
            Assert.True(id.SeedIndex >= 0);
            Assert.True(id.HasPrice);
        }
        // 1-5 pool: WALL_NUT is the real plant; EXPLODE_O_NUT is the non-Actor special card.
        Assert.True(catalog.TryGet("WALL_NUT", out var wallNut));
        Assert.True(wallNut.IsPlant);
        Assert.Equal("P_04", wallNut.ActorId);
        Assert.Equal(3, wallNut.SeedIndex);
        Assert.Equal(50, wallNut.Cost);
        Assert.Equal(3000, wallNut.RechargeTicks);
        Assert.True(catalog.TryGet("EXPLODE_O_NUT", out var explode));
        Assert.False(explode.IsPlant);
        Assert.False(explode.IsActorBacked);
    }

    [Fact]
    public void ExplodeONut_IsNonActorCard_NotInSeedTables_WithExplicitReanimArtAndNoPrice()
    {
        var data = GameDataLoader.LoadEmbedded();
        var catalog = CardCatalog.LoadEmbedded(data);

        // It is NOT in plants.json and NOT in the actor catalog.
        Assert.DoesNotContain(data.Plants, plant => string.Equals(plant.Id, "EXPLODE_O_NUT", StringComparison.OrdinalIgnoreCase));
        var actors = ActorCatalog.LoadEmbedded();
        Assert.False(actors.TryGetByLegacyId("EXPLODE_O_NUT", out _));
        Assert.DoesNotContain(actors.Plants, actor => string.Equals(actor.LegacyId, "EXPLODE_O_NUT", StringComparison.OrdinalIgnoreCase));

        // Canonical uppercase id; lookups are case-insensitive and accept the original SEED_ prefix.
        Assert.True(catalog.TryGet("EXPLODE_O_NUT", out var id));
        foreach (var spelling in new[] { "explode_o_nut", "Explode_O_Nut", " SEED_EXPLODE_O_NUT ", "seed_explode_o_nut" })
        {
            Assert.True(catalog.TryGet(spelling, out var alias), $"alias '{spelling}' not resolved");
            Assert.Same(id, alias);
        }
        Assert.Equal("EXPLODE_O_NUT", id.Id);
        Assert.Equal("EXPLODE_O_NUT", id.DisplayNameKey);
        Assert.Equal("EXPLODE_O_NUT_TOOLTIP", id.TooltipKey);
        Assert.Equal("Explode-o-nut", id.FallbackName);
        Assert.Equal("Explodes on contact", id.FallbackTooltip);
        Assert.Null(id.Cost);
        Assert.False(id.ShowPrice);
        Assert.False(id.HasPrice);
        Assert.Equal(0, id.RechargeTicks);
        Assert.False(id.IsPlant);
        Assert.Equal(-1, id.SeedIndex);
        Assert.Equal(string.Empty, id.ActorId);
        Assert.True(id.IsNonActor);
        Assert.Equal(CardArtKind.Reanim, id.ArtKind);
        Assert.Equal("Wallnut", id.Reanim);
        Assert.Equal("anim_idle", id.Animation);
        Assert.Equal(0f, id.AnimTime);
        Assert.Equal(new CardTint(255, 64, 64, 255), id.ArtTint);
        Assert.Equal(1f, id.ArtScaleX);
        Assert.Equal(1f, id.ArtScaleY);
        Assert.Equal("cards.json", id.Source);
        Assert.True(id.HasExplicitReanim);
        Assert.False(id.HasImage);

        // Unknown ids are rejected; Get throws KeyNotFoundException.
        Assert.False(catalog.TryGet("NOT_A_CARD", out _));
        Assert.False(catalog.TryGet("", out _));
        Assert.False(catalog.TryGet(null, out _));
        Assert.Throws<KeyNotFoundException>(() => catalog.Get("NOT_A_CARD"));
        // The static convenience uses the embedded default catalog.
        Assert.True(CardCatalog.TryResolve("SEED_EXPLODE_O_NUT", out var resolvedByDefault));
        Assert.Equal("EXPLODE_O_NUT", resolvedByDefault.Id);
    }

    [Fact]
    public void Catalog_FromData_UsesThatDataForPlantCostsAndRecharge()
    {
        var data = GameDataLoader.LoadEmbedded();
        data.GetPlant("SUNFLOWER").Cost = 75;
        data.GetPlant("SUNFLOWER").RechargeTicks = 1250;
        var catalog = CardCatalog.LoadEmbedded(data);
        var sunflower = catalog.Get("SUNFLOWER");
        Assert.Equal(75, sunflower.Cost);
        Assert.Equal(1250, sunflower.RechargeTicks);
        // A separate fresh catalog from the original data still has the original numbers.
        var fresh = CardCatalog.LoadEmbedded(GameDataLoader.LoadEmbedded());
        Assert.Equal(50, fresh.Get("SUNFLOWER").Cost);
        Assert.Equal(750, fresh.Get("SUNFLOWER").RechargeTicks);
    }

    [Fact]
    public void Catalog_Create_CanonicalizesIds_AndRejectsDuplicates()
    {
        var catalog = CardCatalog.Create(new[]
        {
            new CardIdentity { Id = "test_image_card", Cost = 25, ShowPrice = true, ArtKind = CardArtKind.Image, ImageFile = "images/test.png" },
            new CardIdentity { Id = "test_free_card", ShowPrice = false, ArtKind = CardArtKind.None },
        });
        Assert.Equal(2, catalog.Count);
        Assert.True(catalog.TryGet("TEST_IMAGE_CARD", out var imageCard));
        Assert.Equal("TEST_IMAGE_CARD", imageCard.Id);
        Assert.Equal("TEST_IMAGE_CARD", imageCard.DisplayNameKey);
        Assert.Equal("TEST_IMAGE_CARD_TOOLTIP", imageCard.TooltipKey);
        Assert.Equal("Test Image Card", imageCard.FallbackName);
        Assert.True(imageCard.HasPrice);
        Assert.True(imageCard.HasImage);
        Assert.True(imageCard.IsNonActor);
        Assert.False(imageCard.IsPlant);
        Assert.True(catalog.TryGet("test_free_card", out var freeCard));
        Assert.Null(freeCard.Cost);
        Assert.False(freeCard.HasPrice);
        Assert.Equal("TEST_FREE_CARD", freeCard.Id);

        Assert.Throws<InvalidDataException>(() => CardCatalog.Create(new[]
        {
            new CardIdentity { Id = "dup_card" }, new CardIdentity { Id = "DUP_CARD" },
        }));
        Assert.Throws<InvalidDataException>(() => CardCatalog.Create(new[] { new CardIdentity { Id = "  " } }));
    }

    [Fact]
    public void CardsJsonExistingTextKeys_ResolveInLocalizedLawnStrings()
    {
        // The identity carries string keys only; the data files already contain EN + CN text.
        var catalog = CardCatalog.Default;
        Assert.True(catalog.TryGet("EXPLODE_O_NUT", out var id));
        var repoRoot = FindRepoRoot();
        var en = Path.Combine(repoRoot, "assets_local", "generated", "startup_slice", "text", "LawnStrings_en.json");
        var cn = Path.Combine(repoRoot, "assets_local", "generated", "startup_slice", "locale", "cn_shared", "strings", "LawnStrings.json");
        Assert.True(File.Exists(en));
        Assert.True(File.Exists(cn));
        using var enDoc = JsonDocument.Parse(File.ReadAllText(en));
        using var cnDoc = JsonDocument.Parse(File.ReadAllText(cn));
        Assert.Equal("Explode-o-nut", enDoc.RootElement.GetProperty(id.DisplayNameKey).GetString());
        Assert.Equal("Explodes on contact", enDoc.RootElement.GetProperty(id.TooltipKey).GetString());
        Assert.Equal("爆炸坚果", cnDoc.RootElement.GetProperty(id.DisplayNameKey).GetString());
        Assert.Equal("僵尸接近后爆炸", cnDoc.RootElement.GetProperty(id.TooltipKey).GetString());
    }

    [Fact]
    public void CardsJsonLoader_ValidatesFields_AndSupportsImageCardsWithOptionalPrice()
    {
        var temp = Path.Combine(Path.GetTempPath(), "pvz-cardcatalog-r26-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            File.WriteAllText(Path.Combine(temp, "cards.json"), """
            {
              "schemaVersion": 1,
              "cards": [
                { "id": "poster_card", "image": "images/poster.png", "imageWidth": 40, "imageHeight": 30, "imageX": 5, "imageY": 15 },
                { "id": "paid_extra", "cost": 25, "rechargeTicks": 750, "image": "images/paid.png" }
              ]
            }
            """);
            var catalog = CardCatalog.LoadFromDirectory(temp);
            Assert.True(catalog.TryGet("POSTER_CARD", out var poster));
            Assert.Equal(CardArtKind.Image, poster.ArtKind);
            Assert.True(poster.HasImage);
            Assert.Equal("images/poster.png", poster.ImageFile);
            Assert.Equal(40f, poster.ImageWidth);
            Assert.Equal(30f, poster.ImageHeight);
            Assert.Equal(5f, poster.ImageX);
            Assert.Equal(15f, poster.ImageY);
            Assert.Null(poster.Cost);
            Assert.False(poster.ShowPrice);   // default: no cost → no price
            Assert.False(poster.HasPrice);
            Assert.Equal(0, poster.RechargeTicks);
            Assert.False(poster.IsPlant);
            Assert.Equal("Poster Card", poster.FallbackName);

            Assert.True(catalog.TryGet("PAID_EXTRA", out var paid));
            Assert.Equal(25, paid.Cost);
            Assert.True(paid.ShowPrice);      // default: cost present → show price
            Assert.True(paid.HasPrice);
            Assert.Equal(750, paid.RechargeTicks);
            Assert.True(paid.IsNonActor);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }

        // Invalid field combinations are rejected with a clear data error.
        AssertBadCards("""{ "cards": [ { "id": "PEASHOOTER" } ] }""");                    // collides with plant card
        AssertBadCards("""{ "cards": [ { "id": "a" }, { "id": "A" } ] }""");              // duplicate
        AssertBadCards("""{ "cards": [ { "id": "bad_tint", "tint": [256, 0, 0] } ] }""");  // channel outside 0..255
        AssertBadCards("""{ "cards": [ { "id": "bad_time", "animTime": 1.0 } ] }""");     // must be < 1
        AssertBadCards("""{ "cards": [ { "id": "both", "reanim": "Wallnut", "image": "a.png" } ] }""");
        AssertBadCards("""{ "cards": [ { "id": "bad_dims", "image": "a.png", "imageWidth": 10 } ] }""");
    }

    private static void AssertBadCards(string json)
    {
        var temp = Path.Combine(Path.GetTempPath(), "pvz-cardcatalog-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            File.WriteAllText(Path.Combine(temp, "cards.json"), json);
            Assert.Throws<InvalidDataException>(() => CardCatalog.LoadFromDirectory(temp));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "project.godot")) &&
                Directory.Exists(Path.Combine(dir.FullName, "assets_local")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root not found from test base directory");
    }
}
