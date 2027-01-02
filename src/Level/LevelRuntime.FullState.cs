using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.2.5 v1125-runtime-state: direct full-state capture/restore for LevelRuntime.
/// Capture walks every gameplay-relevant instance field (including auto-property backing
/// fields) with a deterministic, type-tagged JSON graph. Restore writes those fields back on a
/// freshly constructed same-level runtime without any Step/replay, without drawing RNG, without
/// audio/profile side effects. Only service/config/presentation/callback references are skipped;
/// each skipped field is explicitly listed in the JSON ("skipped") and unknown/unsupported state
/// types fail the capture with the field path instead of being dropped silently.
/// Actor and scene state are assembled by LevelScene (FullState DTO); this file owns only the
/// runtime part.
/// </summary>
public sealed partial class LevelRuntime
{
    public const int FullStateSchemaVersion = 1;
    public const string FullStateRuntimeSchema = "pvz.runtimestate/1";

    // Root fields that are NOT gameplay state: services, immutable config references, callbacks,
    // presentation caches and resume-flow flags. Everything else MUST be captured or capture fails.
    private static readonly Dictionary<string, string> FullStateRootSkips = new(StringComparer.Ordinal)
    {
        ["<Data>k__BackingField"] = "service: GameData",
        ["<Definition>k__BackingField"] = "config: LevelDefinition",
        ["<Plan>k__BackingField"] = "config: LevelPlan",
        ["<Assets>k__BackingField"] = "service: LevelAssets",
        ["<Audio>k__BackingField"] = "service: LevelAudioBridge",
        ["<Bridge>k__BackingField"] = "service: IActorSceneBridge",
        ["<StreetSlots>k__BackingField"] = "config: street preview slots",
        ["<StreetPreview>k__BackingField"] = "config: street preview plan",
        ["<CoinCollectTarget>k__BackingField"] = "presentation: HUD collect target",
        ["<SunCollectTarget>k__BackingField"] = "presentation: HUD collect target",
        ["_cardCatalog"] = "config: card catalog",
        ["_boardMode"] = "service: board-mode handler (holds only the host reference)",
        ["_entityLayerForFx"] = "godot: FX layer node",
        ["_cameraTrack"] = "presentation: camera track",
        ["_survivalRepickCameraTrack"] = "presentation: survival repick camera track",
        ["_mowerCoinSchedule"] = "config: mower coin schedule",
        ["_seed"] = "identity: immutable constructor seed (fresh runtime must use snapshot.Seed)",
        ["_stepCallback"] = "callback: simulation step observer",
        ["_daveTextOverride"] = "callback: Dave text override",
        ["_daveConfig"] = "config: Dave definition",
        ["_daveVariant"] = "config: Dave script variant definition",
        ["_daveStyle"] = "config: Dave line style",
        ["_daveVoicePicker"] = "config: Dave voice picker",
        ["_daveShovel"] = "config: Dave shovel tutorial definition",
        ["_daveMoreSun"] = "config: Dave more-sun definition",
        ["_daveOffer"] = "config: Dave upgrade offer definition",
        ["_deferResumeAudio"] = "flow: deferred audio window controlled by the scene resume flow",
        ["_replayingResume"] = "flow: replay guard (direct restore keeps it false)",
        ["_resumeDigestSections"] = "diagnostic: last ComputeResumeStateDigest sections cache (derived, recomputed on demand)",
    };

    // Graph-level field types that are references to services/config already present on the fresh
    // runtime (never replaced by serialized copies), plus host back-references and caches.
    private static readonly HashSet<Type> FullStateGraphSkipTypes = new()
    {
        typeof(LevelRuntime),
        typeof(LevelAudioBridge),
        typeof(IActorSceneBridge),
        typeof(LevelAssets),
        typeof(GameData),
        typeof(LevelDefinition),
        typeof(LevelPlan),
        typeof(CardCatalog),
        typeof(IBoardMode),
        typeof(LevelConveyorDefinition),
        typeof(LevelDaveDefinition),
        typeof(DaveScriptVariantDefinition),
        typeof(DaveLineStyle),
        typeof(DaveVoicePicker),
        typeof(DaveShovelTutorialDefinition),
        typeof(DaveMoreSunDefinition),
        typeof(DaveUpgradeOfferDefinition),
    };

    // ------------------------------------------------------------------ public API

    /// <summary>Deterministic JSON of this runtime's gameplay state. Throws
    /// InvalidOperationException (with the field path and type) when a gameplay field uses an
    /// unsupported type; nothing is silently dropped.</summary>
    public string CaptureFullStateJson()
    {
        if (!TryCaptureFullStateJson(out var json, out var error))
            throw new InvalidOperationException(error);
        return json;
    }

    public bool TryCaptureFullStateJson(out string json, out string error)
    {
        json = string.Empty;
        error = string.Empty;
        try
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
            {
                var stateWriter = new FullStateWriter(writer);
                writer.WriteStartObject();
                writer.WriteString("schema", FullStateRuntimeSchema);
                writer.WriteString("levelId", Plan.Id);
                writer.WritePropertyName("fields");
                writer.WriteStartObject();
                foreach (var field in FullStateRuntimeFields())
                {
                    if (TryGetRootSkipReason(field, out var reason))
                    {
                        stateWriter.SkipRoot(field.Name, field.FieldType, reason);
                        continue;
                    }
                    object? value;
                    try { value = field.GetValue(this); }
                    catch (Exception exception)
                    {
                        throw new InvalidOperationException($"runtime field '{field.Name}' read failed: {exception.Message}");
                    }
                    writer.WritePropertyName(field.Name);
                    stateWriter.WriteValue(value, field.FieldType, field.Name, 0);
                }
                writer.WriteEndObject();
                writer.WritePropertyName("skipped");
                writer.WriteStartArray();
                foreach (var skip in stateWriter.Skipped)
                {
                    writer.WriteStartObject();
                    writer.WriteString("path", skip.Path);
                    writer.WriteString("type", skip.Type);
                    writer.WriteString("reason", skip.Reason);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            json = Encoding.UTF8.GetString(stream.ToArray());
            return true;
        }
        catch (Exception exception)
        {
            error = "runtime full-state capture failed: " + exception.Message;
            json = string.Empty;
            return false;
        }
    }

    /// <summary>Restores the runtime-owned gameplay fields from CaptureFullStateJson() output.
    /// No Step, no ReplayMidlevelSnapshot, no RNG draw, no audio, no profile, no events/callbacks.
    /// RNG-carrying root fields are written last. On any validation error nothing is applied:
    /// the JSON is parsed and checked first; field application only starts when the whole tree is
    /// readable.</summary>
    public bool RestoreFullStateJson(string json, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "runtime full-state JSON is empty";
            return false;
        }
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schema", out var schema) ||
                schema.ValueKind != JsonValueKind.String ||
                !string.Equals(schema.GetString(), FullStateRuntimeSchema, StringComparison.Ordinal))
            {
                error = "unsupported runtime full-state schema";
                return false;
            }
            if (root.TryGetProperty("levelId", out var levelIdElement) &&
                levelIdElement.ValueKind == JsonValueKind.String &&
                !string.Equals(levelIdElement.GetString(), Plan.Id, StringComparison.Ordinal))
            {
                error = $"runtime full-state level mismatch: payload={levelIdElement.GetString()} runtime={Plan.Id}";
                return false;
            }
            if (!root.TryGetProperty("fields", out var fieldsElement) || fieldsElement.ValueKind != JsonValueKind.Object)
            {
                error = "runtime full-state JSON has no fields object";
                return false;
            }
            var runtimeFields = FullStateRuntimeFields().ToDictionary(f => f.Name, StringComparer.Ordinal);
            foreach (var field in runtimeFields.Values)
            {
                if (TryGetRootSkipReason(field, out _)) continue;
                if (!fieldsElement.TryGetProperty(field.Name, out _))
                {
                    error = $"runtime full-state is missing field '{field.Name}'";
                    return false;
                }
            }
            foreach (var property in fieldsElement.EnumerateObject())
            {
                if (!runtimeFields.TryGetValue(property.Name, out var field))
                {
                    error = $"runtime full-state has unknown field '{property.Name}'";
                    return false;
                }
                if (TryGetRootSkipReason(field, out var skipReason))
                {
                    error = $"runtime full-state includes skipped field '{field.Name}' ({skipReason})";
                    return false;
                }
            }
            var reader = new FullStateReader();
            // Pass 0: every non-RNG field. Pass 1: RNG-carrying fields (Mt19937 state, particle
            // systems with their own Mt19937) written last; no method on them is called meanwhile.
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var field in FullStateRuntimeFields())
                {
                    if (TryGetRootSkipReason(field, out _)) continue;
                    if (IsRngCarrier(field) != (pass == 1)) continue;
                    var element = fieldsElement.GetProperty(field.Name);
                    object? existing;
                    try { existing = field.GetValue(this); }
                    catch { existing = null; }
                    if (!reader.TryReadValue(element, field.FieldType, existing, field.Name, out var value, out var readError))
                    {
                        error = $"runtime full-state field '{field.Name}': {readError}";
                        return false;
                    }
                    try { field.SetValue(this, value); }
                    catch (Exception exception)
                    {
                        error = $"runtime full-state field '{field.Name}' write failed: {exception.Message}";
                        return false;
                    }
                }
            }
            return true;
        }
        catch (Exception exception)
        {
            error = "runtime full-state restore failed: " + exception.Message;
            return false;
        }
    }

    /// <summary>Builds the V2 FullState DTO: runtime JSON captured now, digest measured on the
    /// live state (includes the actor-snapshot section when Bridge is IActorCombatBridge) and the
    /// actor/scene JSON strings stored verbatim (null allowed for runtime-only selftests).</summary>
    public LevelFullStateSnapshot CaptureFullStateSnapshot(string? actorStateJson, string? sceneStateJson)
    {
        var runtimeJson = CaptureFullStateJson();
        var digest = ComputeResumeStateDigest();
        var actorJson = string.IsNullOrEmpty(actorStateJson) ? null : actorStateJson;
        var sceneJson = string.IsNullOrEmpty(sceneStateJson) ? null : sceneStateJson;
        // Size guard (lead v1.2.5 rule): above ~256K chars of raw JSON the three state strings are
        // stored gzip+base64 (Encoding="gzip+base64"); RestoreFullStateSnapshot decompresses the
        // runtime part internally and returns decompressed actor/scene JSON to LevelScene/r163.
        var rawTotal = (long)runtimeJson.Length + (actorJson?.Length ?? 0) + (sceneJson?.Length ?? 0);
        string? encoding = null;
        if (rawTotal > FullStateCompressionThresholdChars)
        {
            runtimeJson = CompressFullStateString(runtimeJson);
            if (actorJson != null) actorJson = CompressFullStateString(actorJson);
            if (sceneJson != null) sceneJson = CompressFullStateString(sceneJson);
            encoding = FullStateGzipBase64;
        }
        return new LevelFullStateSnapshot
        {
            Schema = FullStateSchemaVersion,
            Digest = digest,
            Encoding = encoding,
            RuntimeStateJson = runtimeJson,
            ActorStateJson = actorJson,
            SceneStateJson = sceneJson,
        };
    }

    public const string FullStateGzipBase64 = "gzip+base64";
    public const int FullStateCompressionThresholdChars = 220000;

    internal static string CompressFullStateString(string raw)
    {
        var bytes = Encoding.UTF8.GetBytes(raw);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(bytes, 0, bytes.Length);
        return Convert.ToBase64String(output.ToArray());
    }

    internal static string DecompressFullStateString(string encoded)
    {
        var bytes = Convert.FromBase64String(encoded);
        using var input = new MemoryStream(bytes);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    /// <summary>V2 read: restores the runtime part only and hands the actor/scene JSON strings
    /// back to LevelScene. Does NOT touch the bridge/scene and does NOT verify the digest (the
    /// digest's actor section is only current after the actor bridge restore).</summary>
    public bool RestoreFullStateSnapshot(LevelFullStateSnapshot full, out string? actorStateJson,
        out string? sceneStateJson, out string error)
    {
        actorStateJson = null;
        sceneStateJson = null;
        error = string.Empty;
        if (full == null)
        {
            error = "full state is null";
            return false;
        }
        if (full.Schema != FullStateSchemaVersion)
        {
            error = $"unsupported full state schema {full.Schema}";
            return false;
        }
        if (string.IsNullOrWhiteSpace(full.RuntimeStateJson))
        {
            error = "full state has no runtime state JSON";
            return false;
        }
        var runtimeJson = full.RuntimeStateJson;
        var actorJson = full.ActorStateJson;
        var sceneJson = full.SceneStateJson;
        if (!string.IsNullOrEmpty(full.Encoding))
        {
            if (!string.Equals(full.Encoding, FullStateGzipBase64, StringComparison.Ordinal))
            {
                error = $"unsupported full state encoding '{full.Encoding}'";
                return false;
            }
            try
            {
                runtimeJson = DecompressFullStateString(full.RuntimeStateJson);
                if (!string.IsNullOrWhiteSpace(actorJson)) actorJson = DecompressFullStateString(actorJson);
                if (!string.IsNullOrWhiteSpace(sceneJson)) sceneJson = DecompressFullStateString(sceneJson);
            }
            catch (Exception exception)
            {
                error = "full state decompression failed: " + exception.Message;
                return false;
            }
        }
        if (!RestoreFullStateJson(runtimeJson, out error))
            return false;
        actorStateJson = actorJson;
        sceneStateJson = sceneJson;
        return true;
    }

    /// <summary>Compares the current ComputeResumeStateDigest() with the save-time digest stored
    /// in FullState.Digest. Must be called after the actor bridge has been restored too.</summary>
    public bool VerifyFullStateDigest(string expectedDigest, out string error)
    {
        error = string.Empty;
        var expected = (expectedDigest ?? string.Empty).Trim();
        if (expected.Length == 0)
        {
            error = "full-state digest is empty";
            return false;
        }
        var actual = ComputeResumeStateDigest();
        if (string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            return true;
        error = $"full-state digest mismatch: expected={expected} actual={actual} sections={ResumeDigestSections}";
        return false;
    }

    /// <summary>v1.2.5: same audio tail as the legacy ReplayMidlevelSnapshot ending (Midlevel.cs
    /// 559-583), without any Step: release the deferred-audio window, SetOutputSilent(false) and
    /// restart the level/preview music implied by the restored fields. Call after VerifyFullStateDigest.</summary>
    public void FinishDirectResumeAudio()
    {
        _deferResumeAudio = false;
        Audio.SetOutputSilent(false);
        if (_battleMusicStarted)
        {
            var music = Definition.Music;
            if (IsStormyNight)
                Audio.StopMusic(0f);
            else
                Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
        }
        else if (Phase == LevelPhase.Chooser)
        {
            StartPreviewMusic();
        }
    }

    /// <summary>v1.2.5: optional helper for a future direct Chooser resume (r165 currently keeps
    /// V1 replay for Phase=Chooser). Sets the same restored chooser view the replay tail fills.</summary>
    public void ApplyRestoredChooserSelection(IReadOnlyList<string> selection, string imitaterTargetId = "")
    {
        _restoredChooserSelection.Clear();
        if (selection != null)
            foreach (var seedId in selection)
                if (!string.IsNullOrEmpty(seedId)) _restoredChooserSelection.Add(seedId);
        _restoredChooserImitaterTargetId = NormalizeImitaterTarget(_restoredChooserSelection, imitaterTargetId ?? string.Empty);
    }

    // ------------------------------------------------------------------ root field classification

    private static FieldInfo[]? _fullStateRuntimeFieldCache;

    private static FieldInfo[] FullStateRuntimeFields()
    {
        if (_fullStateRuntimeFieldCache != null) return _fullStateRuntimeFieldCache;
        _fullStateRuntimeFieldCache = typeof(LevelRuntime)
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => !f.IsStatic && !f.IsLiteral)
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .ToArray();
        return _fullStateRuntimeFieldCache;
    }

    private static bool TryGetRootSkipReason(FieldInfo field, out string reason)
    {
        if (FullStateRootSkips.TryGetValue(field.Name, out var explicitReason))
        {
            reason = explicitReason;
            return true;
        }
        if (typeof(Delegate).IsAssignableFrom(field.FieldType))
        {
            reason = "callback: delegate field";
            return true;
        }
        if (typeof(GodotObject).IsAssignableFrom(field.FieldType))
        {
            reason = "godot: GodotObject reference";
            return true;
        }
        reason = string.Empty;
        return false;
    }

    private static bool IsRngCarrier(FieldInfo field)
    {
        var type = field.FieldType;
        return type == typeof(Mt19937) || type == typeof(ProjectileParticleSystem) ||
               type == typeof(PlantingParticleSystem);
    }

    // ------------------------------------------------------------------ graph helpers

    private static string FullStateTypeKey(Type type) =>
        (type.FullName ?? type.Name) + ", " + type.Assembly.GetName().Name;

    private static Type? ResolveFullStateType(string key)
    {
        var type = Type.GetType(key, throwOnError: false);
        if (type != null) return type;
        var comma = key.IndexOf(',');
        if (comma < 0) return null;
        var fullName = key.Substring(0, comma).Trim();
        var assemblyName = key.Substring(comma + 1).Trim();
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!string.Equals(assembly.GetName().Name, assemblyName, StringComparison.Ordinal)) continue;
            type = assembly.GetType(fullName, throwOnError: false);
            if (type != null) return type;
        }
        return null;
    }

    private static List<FieldInfo> GetAllInstanceFields(Type type)
    {
        var fields = new List<FieldInfo>();
        for (var current = type; current != null && current != typeof(object); current = current.BaseType)
            foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!field.IsStatic && !field.IsLiteral && !field.IsInitOnly)
                    fields.Add(field);
        return fields;
    }

    private static List<FieldInfo> GetAllInstanceFieldsIncludingReadonly(Type type)
    {
        var fields = new List<FieldInfo>();
        for (var current = type; current != null && current != typeof(object); current = current.BaseType)
            foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!field.IsStatic && !field.IsLiteral)
                    fields.Add(field);
        return fields;
    }

    private static bool IsGraphSkippedField(FieldInfo field, Type declaringType, out string reason)
    {
        var type = field.FieldType;
        if (typeof(Delegate).IsAssignableFrom(type)) { reason = "callback: delegate field"; return true; }
        if (typeof(GodotObject).IsAssignableFrom(type)) { reason = "godot: GodotObject reference"; return true; }
        if (type == typeof(LevelRuntime) || FullStateGraphSkipTypes.Contains(type))
        {
            reason = "service/config reference (baseline value kept)";
            return true;
        }
        if ((declaringType == typeof(ProjectileParticleSystem) || declaringType == typeof(PlantingParticleSystem)) &&
            field.Name is "_render" or "_renderDirty")
        {
            reason = "presentation: particle render cache (rebuilt from effects)";
            return true;
        }
        reason = string.Empty;
        return false;
    }

    private static Type? GetGenericEnumerableElementType(Type type)
    {
        if (type.IsArray) return type.GetElementType();
        foreach (var iface in type.GetInterfaces())
            if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                return iface.GetGenericArguments()[0];
        return null;
    }

    private static bool IsSetType(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType &&
            (i.GetGenericTypeDefinition() == typeof(ISet<>) || i.GetGenericTypeDefinition() == typeof(IReadOnlySet<>)));

    private static string SortKey(object? value)
    {
        if (value == null) return "\0null";
        if (value is string s) return "s:" + s;
        if (value is IFormattable formattable) return "n:" + formattable.ToString(null, CultureInfo.InvariantCulture);
        return "o:" + FullStateTypeKey(value.GetType());
    }

    // ------------------------------------------------------------------ writer

    private sealed class FullStateWriter
    {
        private readonly Utf8JsonWriter _w;
        private readonly Dictionary<object, int> _ids = new(ReferenceEqualityComparer.Instance);
        private int _nextId = 1;
        public readonly List<(string Path, string Type, string Reason)> Skipped = new();
        private readonly HashSet<string> _skipSeen = new(StringComparer.Ordinal);
        public FullStateWriter(Utf8JsonWriter writer) { _w = writer; }

        public void SkipRoot(string name, Type type, string reason) => RecordSkip(name, type, reason);

        private void RecordSkip(string path, Type type, string reason)
        {
            var normalized = path.Replace("[].", "[]."); // indices already omitted at call sites
            var key = normalized + "|" + (type.FullName ?? type.Name);
            if (_skipSeen.Add(key))
                Skipped.Add((normalized, type.FullName ?? type.Name, reason));
        }

        private int IdFor(object value)
        {
            if (_ids.TryGetValue(value, out var id)) return id;
            id = _nextId++;
            _ids[value] = id;
            return id;
        }

        private bool TryGetId(object value, out int id) => _ids.TryGetValue(value, out id);

        public void WriteValue(object? value, Type declaredType, string path, int depth)
        {
            if (depth > 96) throw new InvalidOperationException($"graph too deep at '{path}'");
            if (value is null) { _w.WriteNullValue(); return; }
            var type = value.GetType();
            switch (value)
            {
                case bool b: _w.WriteBooleanValue(b); return;
                case string s: _w.WriteStringValue(s); return;
                case char c: _w.WriteNumberValue((int)c); return;
                case sbyte v: _w.WriteNumberValue(v); return;
                case byte v: _w.WriteNumberValue(v); return;
                case short v: _w.WriteNumberValue(v); return;
                case ushort v: _w.WriteNumberValue(v); return;
                case int v: _w.WriteNumberValue(v); return;
                case uint v: _w.WriteNumberValue(v); return;
                case long v: _w.WriteNumberValue(v); return;
                case ulong v: _w.WriteNumberValue(v); return;
                case float v:
                    _w.WriteStartObject(); _w.WriteNumber("f", BitConverter.SingleToInt32Bits(v)); _w.WriteEndObject(); return;
                case double v:
                    _w.WriteStartObject(); _w.WriteNumber("d", BitConverter.DoubleToInt64Bits(v)); _w.WriteEndObject(); return;
                case decimal v: _w.WriteStringValue(v.ToString(CultureInfo.InvariantCulture)); return;
            }
            if (type.IsEnum)
            {
                if (Enum.GetUnderlyingType(type) == typeof(ulong))
                    _w.WriteNumberValue(Convert.ToUInt64(value, CultureInfo.InvariantCulture));
                else
                    _w.WriteNumberValue(Convert.ToInt64(value, CultureInfo.InvariantCulture));
                return;
            }
            if (value is IntPtr || value is UIntPtr || value is Type)
                throw new InvalidOperationException($"unsupported type '{type.FullName}' at '{path}'");
            if (value is Array array) { WriteArray(array, type, path, depth); return; }
            if (value is IDictionary dictionary) { WriteDictionary(dictionary, type, path, depth); return; }
            if (value is IEnumerable enumerable) { WriteEnumerable(enumerable, type, path, depth); return; }
            WriteObject(value, type, path, depth);
        }

        private void WriteArray(Array array, Type type, string path, int depth)
        {
            if (TryGetId(array, out var existingId))
            {
                _w.WriteStartObject(); _w.WriteNumber("__ref", existingId); _w.WriteEndObject(); return;
            }
            var id = IdFor(array);
            var elemType = type.GetElementType() ?? typeof(object);
            var rank = array.Rank;
            _w.WriteStartObject();
            _w.WriteString("__t", FullStateTypeKey(type));
            _w.WriteNumber("__id", id);
            if (rank > 1)
            {
                _w.WritePropertyName("__shape");
                _w.WriteStartArray();
                for (var r = 0; r < rank; r++) _w.WriteNumberValue(array.GetLength(r));
                _w.WriteEndArray();
            }
            _w.WritePropertyName("__items");
            _w.WriteStartArray();
            if (rank == 1)
            {
                foreach (var item in array) WriteValue(item, elemType, path + "[]", depth + 1);
            }
            else
            {
                var indices = new int[rank];
                var total = array.Length;
                for (var linear = 0; linear < total; linear++)
                {
                    var remaining = linear;
                    for (var r = rank - 1; r >= 0; r--)
                    {
                        var len = array.GetLength(r);
                        indices[r] = remaining % len;
                        remaining /= len;
                    }
                    WriteValue(array.GetValue(indices), elemType, path + "[]", depth + 1);
                }
            }
            _w.WriteEndArray();
            _w.WriteEndObject();
        }

        private void WriteDictionary(IDictionary dictionary, Type type, string path, int depth)
        {
            if (TryGetId(dictionary, out var existingId))
            {
                _w.WriteStartObject(); _w.WriteNumber("__ref", existingId); _w.WriteEndObject(); return;
            }
            var id = IdFor(dictionary);
            var entryList = new List<(object? Key, object? Value)>();
            foreach (DictionaryEntry entry in dictionary) entryList.Add((entry.Key, entry.Value));
            entryList.Sort((a, b) => string.CompareOrdinal(SortKey(a.Key), SortKey(b.Key)));
            Type keyType = typeof(object), valueType = typeof(object);
            foreach (var iface in type.GetInterfaces())
                if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IDictionary<,>))
                {
                    var args = iface.GetGenericArguments();
                    keyType = args[0]; valueType = args[1];
                }
            _w.WriteStartObject();
            _w.WriteString("__t", FullStateTypeKey(type));
            _w.WriteNumber("__id", id);
            _w.WritePropertyName("__entries");
            _w.WriteStartArray();
            foreach (var (key, val) in entryList)
            {
                _w.WriteStartArray();
                WriteValue(key, keyType, path + "{}key", depth + 1);
                WriteValue(val, valueType, path + "{}val", depth + 1);
                _w.WriteEndArray();
            }
            _w.WriteEndArray();
            _w.WriteEndObject();
        }

        private void WriteEnumerable(IEnumerable enumerable, Type type, string path, int depth)
        {
            if (TryGetId(enumerable, out var existingId))
            {
                _w.WriteStartObject(); _w.WriteNumber("__ref", existingId); _w.WriteEndObject(); return;
            }
            var id = IdFor(enumerable);
            var elemType = GetGenericEnumerableElementType(type) ?? typeof(object);
            var items = new List<object?>();
            foreach (var item in enumerable) items.Add(item);
            if (IsSetType(type)) items.Sort((a, b) => string.CompareOrdinal(SortKey(a), SortKey(b)));
            _w.WriteStartObject();
            _w.WriteString("__t", FullStateTypeKey(type));
            _w.WriteNumber("__id", id);
            _w.WritePropertyName("__items");
            _w.WriteStartArray();
            foreach (var item in items) WriteValue(item, elemType, path + "[]", depth + 1);
            _w.WriteEndArray();
            _w.WriteEndObject();
        }

        private void WriteObject(object value, Type type, string path, int depth)
        {
            var isReference = !type.IsValueType;
            int id = 0;
            if (isReference)
            {
                if (TryGetId(value, out var existingId))
                {
                    _w.WriteStartObject(); _w.WriteNumber("__ref", existingId); _w.WriteEndObject(); return;
                }
                id = IdFor(value);
            }
            _w.WriteStartObject();
            _w.WriteString("__t", FullStateTypeKey(type));
            if (isReference) _w.WriteNumber("__id", id);
            _w.WritePropertyName("__fields");
            _w.WriteStartObject();
            foreach (var field in GetAllInstanceFieldsIncludingReadonly(type).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                var fieldPath = path + "." + field.Name;
                if (IsGraphSkippedField(field, type, out var reason))
                {
                    RecordSkip(fieldPath, field.FieldType, reason);
                    continue;
                }
                object? fieldValue;
                try { fieldValue = field.GetValue(value); }
                catch (Exception exception)
                {
                    throw new InvalidOperationException($"field '{fieldPath}' read failed: {exception.Message}");
                }
                _w.WritePropertyName(field.Name);
                WriteValue(fieldValue, field.FieldType, fieldPath, depth + 1);
            }
            _w.WriteEndObject();
            _w.WriteEndObject();
        }
    }

    // ------------------------------------------------------------------ reader

    private sealed class FullStateReader
    {
        private readonly Dictionary<int, object?> _objects = new();

        public bool TryReadValue(JsonElement element, Type declaredType, object? existing, string path,
            out object? value, out string error)
        {
            value = null;
            error = string.Empty;
            var type = Nullable.GetUnderlyingType(declaredType) ?? declaredType;
            switch (element.ValueKind)
            {
                case JsonValueKind.Null:
                case JsonValueKind.Undefined:
                    value = null;
                    return true;
                case JsonValueKind.True: value = true; return true;
                case JsonValueKind.False: value = false; return true;
                case JsonValueKind.String:
                    if (type == typeof(string)) { value = element.GetString() ?? string.Empty; return true; }
                    if (type == typeof(decimal))
                    {
                        if (!decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var dec))
                        {
                            error = $"invalid decimal at '{path}'";
                            return false;
                        }
                        value = dec;
                        return true;
                    }
                    error = $"unexpected string for type '{type.FullName}' at '{path}'";
                    return false;
                case JsonValueKind.Number:
                    return TryReadNumber(element, type, path, out value, out error);
                case JsonValueKind.Object:
                    if (element.TryGetProperty("f", out var fElement) && fElement.ValueKind == JsonValueKind.Number)
                    {
                        value = BitConverter.Int32BitsToSingle(fElement.GetInt32());
                        return true;
                    }
                    if (element.TryGetProperty("d", out var dElement) && dElement.ValueKind == JsonValueKind.Number)
                    {
                        value = BitConverter.Int64BitsToDouble(dElement.GetInt64());
                        return true;
                    }
                    if (element.TryGetProperty("__ref", out var refElement))
                    {
                        var refId = refElement.GetInt32();
                        if (!_objects.TryGetValue(refId, out var target))
                        {
                            error = $"unresolved object reference {refId} at '{path}'";
                            return false;
                        }
                        value = target;
                        return true;
                    }
                    if (!element.TryGetProperty("__t", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
                    {
                        error = $"object node has no __t at '{path}'";
                        return false;
                    }
                    var typeKey = typeElement.GetString() ?? string.Empty;
                    var resolved = ResolveFullStateType(typeKey);
                    if (resolved == null)
                    {
                        error = $"cannot resolve type '{typeKey}' at '{path}'";
                        return false;
                    }
                    if (element.TryGetProperty("__items", out var itemsElement))
                        return TryReadCollection(element, resolved, itemsElement, declaredType, existing, path, out value, out error);
                    if (element.TryGetProperty("__entries", out var entriesElement))
                        return TryReadDictionary(element, resolved, entriesElement, declaredType, existing, path, out value, out error);
                    if (element.TryGetProperty("__fields", out var fieldsElement))
                        return TryReadObject(element, resolved, fieldsElement, existing, path, out value, out error);
                    error = $"object node of type '{typeKey}' has no payload at '{path}'";
                    return false;
                default:
                    error = $"unsupported JSON token {element.ValueKind} at '{path}'";
                    return false;
            }
        }

        private static bool TryReadNumber(JsonElement element, Type type, string path, out object? value, out string error)
        {
            value = null;
            error = string.Empty;
            try
            {
                if (type.IsEnum)
                {
                    if (Enum.GetUnderlyingType(type) == typeof(ulong))
                        value = Enum.ToObject(type, element.GetUInt64());
                    else
                        value = Enum.ToObject(type, element.GetInt64());
                    return true;
                }
                switch (Type.GetTypeCode(type))
                {
                    case TypeCode.SByte: value = element.GetSByte(); return true;
                    case TypeCode.Byte: value = element.GetByte(); return true;
                    case TypeCode.Int16: value = element.GetInt16(); return true;
                    case TypeCode.UInt16: value = element.GetUInt16(); return true;
                    case TypeCode.Int32: value = element.GetInt32(); return true;
                    case TypeCode.UInt32: value = element.GetUInt32(); return true;
                    case TypeCode.Int64: value = element.GetInt64(); return true;
                    case TypeCode.UInt64: value = element.GetUInt64(); return true;
                    case TypeCode.Boolean: value = element.GetInt64() != 0; return true;
                    case TypeCode.Char: value = (char)element.GetInt32(); return true;
                    case TypeCode.Single: value = element.GetSingle(); return true;
                    case TypeCode.Double: value = element.GetDouble(); return true;
                    case TypeCode.Decimal: value = element.GetDecimal(); return true;
                    case TypeCode.String: value = element.GetRawText(); return true;
                    default:
                        value = element.GetInt64();
                        return true;
                }
            }
            catch (Exception exception)
            {
                error = $"invalid number for '{type.FullName}' at '{path}': {exception.Message}";
                return false;
            }
        }

        private bool TryReadObject(JsonElement element, Type type, JsonElement fieldsElement, object? existing,
            string path, out object? value, out string error)
        {
            value = null;
            error = string.Empty;
            var isReference = !type.IsValueType;
            var target = existing != null && type.IsInstanceOfType(existing) ? existing : null;
            if (isReference)
            {
                if (target == null) target = RuntimeHelpers.GetUninitializedObject(type);
                if (element.TryGetProperty("__id", out var idElement) && idElement.ValueKind == JsonValueKind.Number)
                    _objects[idElement.GetInt32()] = target;
            }
            else if (target == null)
            {
                target = Activator.CreateInstance(type);
            }
            if (target == null)
            {
                error = $"cannot allocate '{type.FullName}' at '{path}'";
                return false;
            }
            var fieldMap = GetAllInstanceFieldsIncludingReadonly(type)
                .ToDictionary(f => f.Name, StringComparer.Ordinal);
            foreach (var property in fieldsElement.EnumerateObject())
            {
                if (!fieldMap.TryGetValue(property.Name, out var field))
                {
                    error = $"unknown field '{property.Name}' for type '{type.FullName}' at '{path}'";
                    return false;
                }
                object? existingField = null;
                try { existingField = field.GetValue(target); } catch { }
                if (!TryReadValue(property.Value, field.FieldType, existingField,
                        path + "." + property.Name, out var fieldValue, out error))
                    return false;
                try { field.SetValue(target, fieldValue); }
                catch (Exception exception)
                {
                    error = $"field '{property.Name}' write failed at '{path}': {exception.Message}";
                    return false;
                }
            }
            value = target;
            return true;
        }

        private bool TryReadDictionary(JsonElement element, Type type, JsonElement entriesElement,
            Type declaredType, object? existing, string path, out object? value, out string error)
        {
            value = null;
            error = string.Empty;
            Type keyType = typeof(object), valueType = typeof(object);
            foreach (var iface in type.GetInterfaces())
                if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IDictionary<,>))
                {
                    var args = iface.GetGenericArguments();
                    keyType = args[0]; valueType = args[1];
                }
            object? target = existing != null && type.IsInstanceOfType(existing) ? existing : null;
            if (target == null) target = Activator.CreateInstance(type);
            if (target is not IDictionary dictionary)
            {
                error = $"type '{type.FullName}' is not a mutable IDictionary at '{path}'";
                return false;
            }
            if (element.TryGetProperty("__id", out var idElement) && idElement.ValueKind == JsonValueKind.Number)
                _objects[idElement.GetInt32()] = target;
            dictionary.Clear();
            var index = 0;
            foreach (var entry in entriesElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Array || entry.GetArrayLength() != 2)
                {
                    error = $"dictionary entry is not a [key,value] pair at '{path}'";
                    return false;
                }
                if (!TryReadValue(entry[0], keyType, null, path + "{}key", out var key, out error)) return false;
                if (!TryReadValue(entry[1], valueType, null, path + "{}val", out var val, out error)) return false;
                try { dictionary[key!] = val; }
                catch (Exception exception)
                {
                    error = $"dictionary insert failed at '{path}' index {index}: {exception.Message}";
                    return false;
                }
                index++;
            }
            value = target;
            return true;
        }

        private bool TryReadCollection(JsonElement element, Type type, JsonElement itemsElement,
            Type declaredType, object? existing, string path, out object? value, out string error)
        {
            value = null;
            error = string.Empty;
            var elemType = type.IsArray ? type.GetElementType() : GetGenericEnumerableElementType(type);
            elemType ??= GetGenericEnumerableElementType(declaredType) ?? typeof(object);
            if (type.IsArray)
            {
                var rank = type.GetArrayRank();
                int[] lengths;
                if (rank > 1)
                {
                    if (!element.TryGetProperty("__shape", out var shapeElement) ||
                        shapeElement.ValueKind != JsonValueKind.Array || shapeElement.GetArrayLength() != rank)
                    {
                        error = $"multi-dimensional array has no valid __shape at '{path}'";
                        return false;
                    }
                    lengths = new int[rank];
                    for (var r = 0; r < rank; r++) lengths[r] = shapeElement[r].GetInt32();
                }
                else
                {
                    lengths = new[] { itemsElement.GetArrayLength() };
                }
                var count = 1;
                foreach (var len in lengths) count *= len;
                if (itemsElement.GetArrayLength() != count)
                {
                    error = $"array length mismatch at '{path}': items={itemsElement.GetArrayLength()} shapeCount={count}";
                    return false;
                }
                Array targetArray;
                if (existing is Array existingArray && existingArray.GetType() == type &&
                    existingArray.Rank == rank && ShapesEqual(existingArray, lengths))
                    targetArray = existingArray;
                else
                    targetArray = Array.CreateInstance(elemType, lengths);
                if (element.TryGetProperty("__id", out var idElement) && idElement.ValueKind == JsonValueKind.Number)
                    _objects[idElement.GetInt32()] = targetArray;
                var linear = 0;
                var indices = new int[rank];
                foreach (var itemElement in itemsElement.EnumerateArray())
                {
                    object? itemExisting = null;
                    if (rank == 1) itemExisting = targetArray.GetValue(linear);
                    else
                    {
                        var remaining = linear;
                        for (var r = rank - 1; r >= 0; r--)
                        {
                            var len = lengths[r];
                            indices[r] = remaining % len;
                            remaining /= len;
                        }
                        itemExisting = targetArray.GetValue(indices);
                    }
                    if (!TryReadValue(itemElement, elemType, itemExisting, path + "[]", out var item, out error))
                        return false;
                    if (rank == 1) targetArray.SetValue(item, linear);
                    else targetArray.SetValue(item, indices);
                    linear++;
                }
                value = targetArray;
                return true;
            }
            var items = new List<object?>();
            foreach (var itemElement in itemsElement.EnumerateArray())
            {
                if (!TryReadValue(itemElement, elemType, null, path + "[]", out var item, out error)) return false;
                items.Add(item);
            }
            object? target = existing != null && type.IsInstanceOfType(existing) ? existing : null;
            if (target == null)
            {
                try { target = Activator.CreateInstance(type); }
                catch (Exception exception)
                {
                    error = $"cannot create collection '{type.FullName}' at '{path}': {exception.Message}";
                    return false;
                }
            }
            if (element.TryGetProperty("__id", out var collectionId) && collectionId.ValueKind == JsonValueKind.Number)
                _objects[collectionId.GetInt32()] = target;
            if (!TryFillCollection(target!, type, elemType, items, path, out error)) return false;
            value = target;
            return true;
        }

        private static bool ShapesEqual(Array array, int[] lengths)
        {
            for (var r = 0; r < lengths.Length; r++)
                if (array.GetLength(r) != lengths[r]) return false;
            return true;
        }

        private static bool TryFillCollection(object target, Type type, Type elemType, List<object?> items,
            string path, out string error)
        {
            error = string.Empty;
            try
            {
                var genericDef = type.IsGenericType ? type.GetGenericTypeDefinition() : null;
                if (genericDef == typeof(Queue<>))
                {
                    InvokeCollectionMethod(target, "Clear");
                    var enqueue = type.GetMethod("Enqueue")!;
                    foreach (var item in items) enqueue.Invoke(target, new[] { item });
                    return true;
                }
                if (genericDef == typeof(Stack<>))
                {
                    InvokeCollectionMethod(target, "Clear");
                    var push = type.GetMethod("Push")!;
                    for (var i = items.Count - 1; i >= 0; i--) push.Invoke(target, new[] { items[i] });
                    return true;
                }
                if (target is IList list)
                {
                    list.Clear();
                    foreach (var item in items) list.Add(item);
                    return true;
                }
                if (IsSetType(type))
                {
                    InvokeCollectionMethod(target, "Clear");
                    var add = type.GetMethod("Add", new[] { elemType }) ?? type.GetMethod("Add");
                    if (add == null) { error = $"set '{type.FullName}' has no Add at '{path}'"; return false; }
                    foreach (var item in items) add.Invoke(target, new[] { item });
                    return true;
                }
                error = $"collection '{type.FullName}' is not supported at '{path}'";
                return false;
            }
            catch (Exception exception)
            {
                error = $"collection '{type.FullName}' fill failed at '{path}': {exception.Message}";
                return false;
            }
        }

        private static void InvokeCollectionMethod(object target, string name)
        {
            var method = target.GetType().GetMethod(name, Type.EmptyTypes);
            method?.Invoke(target, null);
        }
    }
}
