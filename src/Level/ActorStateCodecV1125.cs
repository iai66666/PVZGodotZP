using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.2.5 v1125-actor-state: reflection field codec for the actor-scene bridge snapshot.
/// Type-directed JSON: primitives/strings/enums/Godot value types/native collections/custom
/// PVZGodotZP classes and structs (private backing fields included). Configuration reference
/// fields are encoded as indices into a deterministic candidate list (definition graph +
/// component object graph) so ReferenceEquals semantics survive the restore. Service
/// references (ActorDefinition/Catalog/IActorHost/Godot nodes/delegates) are skipped and
/// reported by the caller. Mt19937 is restored in place (state/index/draw count).
/// </summary>
internal static class ActorStateCodecV1125
{
    public const BindingFlags FieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static bool IsConfigRefType(Type t) =>
        t.IsClass && !t.IsAbstract && !typeof(GodotObject).IsAssignableFrom(t) &&
        (t.Name.EndsWith("Definition", StringComparison.Ordinal) ||
         t == typeof(ActorCatalog) || t == typeof(ReanimAssetLibrary));

    public static bool IsSupportedLeaf(Type t) =>
        t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) ||
        t == typeof(Vector2) || t == typeof(Vector2I) || t == typeof(Vector3) || t == typeof(Vector3I) ||
        t == typeof(Vector4) || t == typeof(Vector4I) || t == typeof(Color) ||
        t == typeof(Transform2D) || t == typeof(Transform3D) || t == typeof(Rect2) || t == typeof(Rect2I) ||
        t == typeof(Quaternion) || t == typeof(Aabb) || t == typeof(Basis) || t == typeof(Projection);

    public static bool IsSupportedValueType(Type t)
    {
        if (IsSupportedLeaf(t) || t == typeof(Mt19937)) return true;
        var underlying = Nullable.GetUnderlyingType(t);
        if (underlying != null) return IsSupportedValueType(underlying);
        if (t.IsArray) return t.GetArrayRank() == 1 && IsSupportedValueType(t.GetElementType()!);
        if (t.IsGenericType)
        {
            var def = t.GetGenericTypeDefinition();
            var args = t.GetGenericArguments();
            if (def == typeof(List<>) || def == typeof(HashSet<>) || def == typeof(Queue<>) || def == typeof(Stack<>))
                return IsSupportedValueType(args[0]);
            if (def == typeof(Dictionary<,>))
                return IsSupportedValueType(args[0]) && IsSupportedValueType(args[1]);
            return false;
        }
        if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)) return true;
        if (t.IsInterface || typeof(Delegate).IsAssignableFrom(t) || typeof(GodotObject).IsAssignableFrom(t))
            return false;
        var ns = t.Namespace ?? string.Empty;
        if (!ns.StartsWith("PVZGodotZP", StringComparison.Ordinal)) return false;
        if (t == typeof(ActorInstance) || typeof(IActorComponent).IsAssignableFrom(t) ||
            typeof(IActorHost).IsAssignableFrom(t) || typeof(Actor).IsAssignableFrom(t) ||
            t == typeof(ActorCatalog) || t == typeof(ReanimAssetLibrary)) return false;
        return true;
    }

    public static List<FieldInfo> OrderedFields(Type type)
    {
        var chain = new List<Type>();
        for (var t = type; t != null && t != typeof(object); t = t.BaseType) chain.Add(t);
        chain.Reverse();
        var result = new List<FieldInfo>();
        foreach (var t in chain)
        {
            foreach (var f in t.GetFields(FieldFlags | BindingFlags.DeclaredOnly)
                         .Where(f => !f.IsStatic && !f.IsLiteral)
                         .OrderBy(f => f.MetadataToken))
                result.Add(f);
        }
        return result;
    }

    public static FieldInfo? FindField(Type type, string name)
    {
        for (var t = type; t != null; t = t.BaseType)
        {
            var f = t.GetField(name, FieldFlags | BindingFlags.DeclaredOnly);
            if (f != null) return f;
        }
        return null;
    }

    // ---------------------------------------------------------------- encode

    public static JsonObject EncodeFields(object target, ActorStateRefRegistry? refs = null,
        Func<FieldInfo, object?, bool>? allow = null)
    {
        var result = new JsonObject();
        if (target is IActorComponent) refs = null;
        var stack = new HashSet<object>(ReferenceEqualityComparer.Instance);
        stack.Add(target);
        foreach (var field in OrderedFields(target.GetType()))
        {
            if (typeof(GodotObject).IsAssignableFrom(field.FieldType) ||
                typeof(Delegate).IsAssignableFrom(field.FieldType) ||
                typeof(IActorHost).IsAssignableFrom(field.FieldType)) continue;
            var value = field.GetValue(target);
            if (allow != null && !allow(field, value)) continue;
            if (TryEncodeValue(value, field.FieldType, refs, stack, 0, out var node))
                result[field.Name] = node;
        }
        return result;
    }

    public static bool TryEncodeValue(object? value, Type declaredType, ActorStateRefRegistry? refs,
        HashSet<object>? stack, int depth, out JsonNode? node)
    {
        node = null;
        if (depth > 14) return false;
        var t = declaredType;
        var underlying = Nullable.GetUnderlyingType(t);
        if (underlying != null) t = underlying;
        if (value == null)
        {
            if (!t.IsValueType || underlying != null || t.IsClass || t.IsInterface)
            {
                node = null;
                return true;
            }
            return false;
        }

        if (IsConfigRefType(t))
        {
            if (refs == null) return false;
            node = new JsonObject { ["$ref"] = refs.TryGetIndex(value, out var index) ? index : -1 };
            if (index < 0) refs.MissingRefs.Add(t.Name);
            return true;
        }
        if (value is IActorComponent component)
        {
            if (refs != null && refs.TryGetComponentIndex(component, out var ci))
            {
                node = new JsonObject { ["$comp"] = ci };
                return true;
            }
            return false;
        }

        if (value is string s) { node = JsonValue.Create(s); return true; }
        if (value is bool b) { node = JsonValue.Create(b); return true; }
        if (value is char c) { node = JsonValue.Create((int)c); return true; }
        if (value is float f) { node = float.IsFinite(f) ? JsonValue.Create(f) : JsonValue.Create(float.IsNaN(f) ? "NaN" : (f > 0 ? "Infinity" : "-Infinity")); return true; }
        if (value is double d) { node = double.IsFinite(d) ? JsonValue.Create(d) : JsonValue.Create(double.IsNaN(d) ? "NaN" : (d > 0 ? "Infinity" : "-Infinity")); return true; }
        if (value is decimal m) { node = JsonValue.Create(m.ToString(CultureInfo.InvariantCulture)); return true; }
        if (t.IsEnum) { node = JsonValue.Create(Convert.ToInt64(value, CultureInfo.InvariantCulture)); return true; }
        if (value is sbyte or byte or short or ushort or int or uint or long or ulong)
        {
            node = JsonValue.Create(Convert.ToDecimal(value, CultureInfo.InvariantCulture));
            return true;
        }

        if (value is Mt19937 mt)
        {
            var state = (uint[]?)typeof(Mt19937).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mt);
            var index = (int)(typeof(Mt19937).GetField("_index", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mt) ?? 0);
            var arr = new JsonArray();
            if (state != null) foreach (var x in state) arr.Add((long)x);
            node = new JsonObject { ["$mt"] = arr, ["i"] = index, ["d"] = mt.DrawCount };
            return true;
        }

        if (value is Vector2 v2) { node = new JsonObject { ["x"] = v2.X, ["y"] = v2.Y }; return true; }
        if (value is Vector2I v2i) { node = new JsonObject { ["x"] = v2i.X, ["y"] = v2i.Y }; return true; }
        if (value is Vector3 v3) { node = new JsonObject { ["x"] = v3.X, ["y"] = v3.Y, ["z"] = v3.Z }; return true; }
        if (value is Vector3I v3i) { node = new JsonObject { ["x"] = v3i.X, ["y"] = v3i.Y, ["z"] = v3i.Z }; return true; }
        if (value is Vector4 v4) { node = new JsonObject { ["x"] = v4.X, ["y"] = v4.Y, ["z"] = v4.Z, ["w"] = v4.W }; return true; }
        if (value is Vector4I v4i) { node = new JsonObject { ["x"] = v4i.X, ["y"] = v4i.Y, ["z"] = v4i.Z, ["w"] = v4i.W }; return true; }
        if (value is Color col) { node = new JsonObject { ["r"] = col.R, ["g"] = col.G, ["b"] = col.B, ["a"] = col.A }; return true; }
        if (value is Quaternion q) { node = new JsonObject { ["x"] = q.X, ["y"] = q.Y, ["z"] = q.Z, ["w"] = q.W }; return true; }
        if (value is Rect2 r2) { node = new JsonObject { ["px"] = r2.Position.X, ["py"] = r2.Position.Y, ["sx"] = r2.Size.X, ["sy"] = r2.Size.Y }; return true; }
        if (value is Rect2I r2i) { node = new JsonObject { ["px"] = r2i.Position.X, ["py"] = r2i.Position.Y, ["sx"] = r2i.Size.X, ["sy"] = r2i.Size.Y }; return true; }
        if (value is Transform2D tx2)
        {
            node = new JsonObject
            {
                ["xx"] = tx2.X.X, ["xy"] = tx2.X.Y, ["yx"] = tx2.Y.X, ["yy"] = tx2.Y.Y,
                ["ox"] = tx2.Origin.X, ["oy"] = tx2.Origin.Y,
            };
            return true;
        }
        if (value is Transform3D tx3)
        {
            node = new JsonObject
            {
                ["xx"] = tx3.Basis.X.X, ["xy"] = tx3.Basis.X.Y, ["xz"] = tx3.Basis.X.Z,
                ["yx"] = tx3.Basis.Y.X, ["yy"] = tx3.Basis.Y.Y, ["yz"] = tx3.Basis.Y.Z,
                ["zx"] = tx3.Basis.Z.X, ["zy"] = tx3.Basis.Z.Y, ["zz"] = tx3.Basis.Z.Z,
                ["ox"] = tx3.Origin.X, ["oy"] = tx3.Origin.Y, ["oz"] = tx3.Origin.Z,
            };
            return true;
        }
        if (value is Basis bs)
        {
            node = new JsonObject
            {
                ["xx"] = bs.X.X, ["xy"] = bs.X.Y, ["xz"] = bs.X.Z,
                ["yx"] = bs.Y.X, ["yy"] = bs.Y.Y, ["yz"] = bs.Y.Z,
                ["zx"] = bs.Z.X, ["zy"] = bs.Z.Y, ["zz"] = bs.Z.Z,
            };
            return true;
        }
        if (value is Aabb ab)
        {
            node = new JsonObject
            {
                ["px"] = ab.Position.X, ["py"] = ab.Position.Y, ["pz"] = ab.Position.Z,
                ["sx"] = ab.Size.X, ["sy"] = ab.Size.Y, ["sz"] = ab.Size.Z,
            };
            return true;
        }
        if (value is Projection pr)
        {
            node = new JsonObject
            {
                ["xx"] = pr.X.X, ["xy"] = pr.X.Y, ["xz"] = pr.X.Z, ["xw"] = pr.X.W,
                ["yx"] = pr.Y.X, ["yy"] = pr.Y.Y, ["yz"] = pr.Y.Z, ["yw"] = pr.Y.W,
                ["zx"] = pr.Z.X, ["zy"] = pr.Z.Y, ["zz"] = pr.Z.Z, ["zw"] = pr.Z.W,
                ["wx"] = pr.W.X, ["wy"] = pr.W.Y, ["wz"] = pr.W.Z, ["ww"] = pr.W.W,
            };
            return true;
        }

        if (value is GodotObject || value is Delegate) return false;

        if (value is IDictionary dict)
        {
            var entries = new JsonArray();
            foreach (DictionaryEntry entry in dict)
            {
                if (!TryEncodeValue(entry.Key, entry.Key.GetType(), refs, stack, depth + 1, out var k) ||
                    !TryEncodeValue(entry.Value, entry.Value?.GetType() ?? typeof(object), refs, stack, depth + 1, out var v))
                    return false;
                entries.Add(new JsonArray(k, v));
            }
            node = entries;
            return true;
        }

        if (value is IEnumerable enumerable && value is not string)
        {
            var items = new JsonArray();
            foreach (var item in enumerable)
            {
                if (!TryEncodeValue(item, item?.GetType() ?? typeof(object), refs, stack, depth + 1, out var itemNode))
                    return false;
                items.Add(itemNode);
            }
            node = items;
            return true;
        }

        var type = value.GetType();
        if (!IsSupportedValueType(type)) return false;
        if (stack != null && value.GetType().IsClass)
        {
            if (!stack.Add(value)) return false;
        }
        var obj = new JsonObject();
        foreach (var field in OrderedFields(type))
        {
            var fv = field.GetValue(value);
            if (TryEncodeValue(fv, field.FieldType, refs, stack, depth + 1, out var fnode))
                obj[field.Name] = fnode;
        }
        if (stack != null && value.GetType().IsClass) stack.Remove(value);
        node = obj;
        return true;
    }

    // ---------------------------------------------------------------- decode

    public static void DecodeFields(object target, JsonObject fields, ActorStateRefRegistry? refs)
    {
        var type = target.GetType();
        foreach (var pair in fields)
        {
            var field = FindField(type, pair.Key);
            if (field == null) { refs?.Warnings.Add($"unknown field {type.Name}.{pair.Key}"); continue; }
            try
            {
                if (refs != null && IsConfigRefType(field.FieldType) && pair.Value is JsonObject ro && ro.ContainsKey("$ref"))
                {
                    var index = ro["$ref"]?.GetValue<int>() ?? -1;
                    var resolved = refs.Resolve(index, field.FieldType);
                    field.SetValue(target, resolved);
                    continue;
                }
                var decoded = DecodeValue(pair.Value, field.FieldType, refs, field.GetValue(target));
                if (decoded.Success) SetFieldValue(target, field, decoded.Value, refs);
                else refs?.Warnings.Add($"field {type.Name}.{field.Name}: {decoded.Error}");
            }
            catch (Exception ex)
            {
                refs?.Warnings.Add($"field {type.Name}.{field.Name}: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    public static void SetFieldValue(object target, FieldInfo field, object? value, ActorStateRefRegistry? refs)
    {
        try { field.SetValue(target, value); }
        catch (Exception ex)
        {
            if (!field.IsInitOnly) { refs?.Warnings.Add($"set {field.Name}: {ex.Message}"); return; }
            // .NET instance initonly fields are writable via reflection on some runtimes only.
            // Fall back to the backing storage of the runtime field when SetValue is denied.
            refs?.Warnings.Add($"readonly field {target.GetType().Name}.{field.Name} not assignable: {ex.GetType().Name}");
        }
    }

    public readonly struct DecodeResult
    {
        public readonly bool Success;
        public readonly object? Value;
        public readonly string Error;
        public DecodeResult(bool success, object? value, string error = "") { Success = success; Value = value; Error = error; }
        public static DecodeResult Ok(object? value) => new(true, value);
        public static DecodeResult Fail(string error) => new(false, null, error);
    }

    public static DecodeResult DecodeValue(JsonNode? node, Type declaredType, ActorStateRefRegistry? refs, object? existing = null)
    {
        var t = declaredType;
        var underlying = Nullable.GetUnderlyingType(t);
        if (underlying != null) t = underlying;
        if (node == null)
        {
            return (t.IsClass || t.IsInterface || underlying != null) ? DecodeResult.Ok(null) : DecodeResult.Fail("null for value type");
        }

        if (IsConfigRefType(t))
        {
            if (refs != null && node is JsonObject ro && ro.ContainsKey("$ref"))
            {
                var index = ro["$ref"]?.GetValue<int>() ?? -1;
                return DecodeResult.Ok(refs.Resolve(index, t));
            }
            return DecodeResult.Ok(null);
        }
        if (node is JsonObject co && co.ContainsKey("$comp"))
        {
            var index = co["$comp"]?.GetValue<int>() ?? -1;
            var component = refs?.ResolveComponent(index, t);
            return component != null ? DecodeResult.Ok(component) : DecodeResult.Fail("component ref unresolved");
        }

        try
        {
            if (t == typeof(string)) return DecodeResult.Ok(node.GetValue<string>());
            if (t == typeof(bool)) return DecodeResult.Ok(node.GetValue<bool>());
            if (t == typeof(char)) return DecodeResult.Ok((char)node.GetValue<int>());
            if (t == typeof(float))
            {
                if (node is JsonValue jv && jv.TryGetValue<string>(out var fs))
                    return DecodeResult.Ok(fs == "NaN" ? float.NaN : fs.StartsWith("-") ? float.NegativeInfinity : float.PositiveInfinity);
                return DecodeResult.Ok(node.GetValue<float>());
            }
            if (t == typeof(double))
            {
                if (node is JsonValue jv && jv.TryGetValue<string>(out var ds))
                    return DecodeResult.Ok(ds == "NaN" ? double.NaN : ds.StartsWith("-") ? double.NegativeInfinity : double.PositiveInfinity);
                return DecodeResult.Ok(node.GetValue<double>());
            }
            if (t == typeof(decimal)) return DecodeResult.Ok(decimal.Parse(node.GetValue<string>(), CultureInfo.InvariantCulture));
            if (t.IsEnum) return DecodeResult.Ok(Enum.ToObject(t, node.GetValue<long>()));
            if (t == typeof(sbyte)) return DecodeResult.Ok((sbyte)node.GetValue<long>());
            if (t == typeof(byte)) return DecodeResult.Ok((byte)node.GetValue<long>());
            if (t == typeof(short)) return DecodeResult.Ok((short)node.GetValue<long>());
            if (t == typeof(ushort)) return DecodeResult.Ok((ushort)node.GetValue<long>());
            if (t == typeof(int)) return DecodeResult.Ok(node.GetValue<int>());
            if (t == typeof(uint)) return DecodeResult.Ok((uint)node.GetValue<long>());
            if (t == typeof(long)) return DecodeResult.Ok(node.GetValue<long>());
            if (t == typeof(ulong)) return DecodeResult.Ok((ulong)node.GetValue<long>());

            if (t == typeof(Mt19937))
            {
                if (node is JsonObject mo && mo.ContainsKey("$mt") && mo["$mt"] is JsonArray mts)
                {
                    var state = existing as Mt19937;
                    if (state == null) return DecodeResult.Fail("Mt19937 target missing");
                    var target = (uint[]?)typeof(Mt19937).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(state);
                    if (target != null)
                        for (var i = 0; i < target.Length && i < mts.Count; i++) target[i] = (uint)(mts[i]?.GetValue<long>() ?? 0);
                    typeof(Mt19937).GetField("_index", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(state, mo["i"]?.GetValue<int>() ?? 0);
                    var dc = typeof(Mt19937).GetProperty("DrawCount", BindingFlags.Instance | BindingFlags.Public);
                    dc?.SetValue(state, mo["d"]?.GetValue<long>() ?? 0);
                    return DecodeResult.Ok(state);
                }
                return DecodeResult.Fail("Mt19937 payload missing");
            }

            if (t == typeof(Vector2)) { var o = node.AsObject(); return DecodeResult.Ok(new Vector2(o["x"]!.GetValue<float>(), o["y"]!.GetValue<float>())); }
            if (t == typeof(Vector2I)) { var o = node.AsObject(); return DecodeResult.Ok(new Vector2I(o["x"]!.GetValue<int>(), o["y"]!.GetValue<int>())); }
            if (t == typeof(Vector3)) { var o = node.AsObject(); return DecodeResult.Ok(new Vector3(o["x"]!.GetValue<float>(), o["y"]!.GetValue<float>(), o["z"]!.GetValue<float>())); }
            if (t == typeof(Vector3I)) { var o = node.AsObject(); return DecodeResult.Ok(new Vector3I(o["x"]!.GetValue<int>(), o["y"]!.GetValue<int>(), o["z"]!.GetValue<int>())); }
            if (t == typeof(Vector4)) { var o = node.AsObject(); return DecodeResult.Ok(new Vector4(o["x"]!.GetValue<float>(), o["y"]!.GetValue<float>(), o["z"]!.GetValue<float>(), o["w"]!.GetValue<float>())); }
            if (t == typeof(Vector4I)) { var o = node.AsObject(); return DecodeResult.Ok(new Vector4I(o["x"]!.GetValue<int>(), o["y"]!.GetValue<int>(), o["z"]!.GetValue<int>(), o["w"]!.GetValue<int>())); }
            if (t == typeof(Color)) { var o = node.AsObject(); return DecodeResult.Ok(new Color(o["r"]!.GetValue<float>(), o["g"]!.GetValue<float>(), o["b"]!.GetValue<float>(), o["a"]!.GetValue<float>())); }
            if (t == typeof(Quaternion)) { var o = node.AsObject(); return DecodeResult.Ok(new Quaternion(o["x"]!.GetValue<float>(), o["y"]!.GetValue<float>(), o["z"]!.GetValue<float>(), o["w"]!.GetValue<float>())); }
            if (t == typeof(Rect2)) { var o = node.AsObject(); return DecodeResult.Ok(new Rect2(o["px"]!.GetValue<float>(), o["py"]!.GetValue<float>(), o["sx"]!.GetValue<float>(), o["sy"]!.GetValue<float>())); }
            if (t == typeof(Rect2I)) { var o = node.AsObject(); return DecodeResult.Ok(new Rect2I(o["px"]!.GetValue<int>(), o["py"]!.GetValue<int>(), o["sx"]!.GetValue<int>(), o["sy"]!.GetValue<int>())); }
            if (t == typeof(Transform2D))
            {
                var o = node.AsObject();
                return DecodeResult.Ok(new Transform2D(new Vector2(o["xx"]!.GetValue<float>(), o["xy"]!.GetValue<float>()),
                    new Vector2(o["yx"]!.GetValue<float>(), o["yy"]!.GetValue<float>()),
                    new Vector2(o["ox"]!.GetValue<float>(), o["oy"]!.GetValue<float>())));
            }
            if (t == typeof(Transform3D))
            {
                var o = node.AsObject();
                var b = new Basis(new Vector3(o["xx"]!.GetValue<float>(), o["xy"]!.GetValue<float>(), o["xz"]!.GetValue<float>()),
                    new Vector3(o["yx"]!.GetValue<float>(), o["yy"]!.GetValue<float>(), o["yz"]!.GetValue<float>()),
                    new Vector3(o["zx"]!.GetValue<float>(), o["zy"]!.GetValue<float>(), o["zz"]!.GetValue<float>()));
                return DecodeResult.Ok(new Transform3D(b, new Vector3(o["ox"]!.GetValue<float>(), o["oy"]!.GetValue<float>(), o["oz"]!.GetValue<float>())));
            }
            if (t == typeof(Basis))
            {
                var o = node.AsObject();
                return DecodeResult.Ok(new Basis(new Vector3(o["xx"]!.GetValue<float>(), o["xy"]!.GetValue<float>(), o["xz"]!.GetValue<float>()),
                    new Vector3(o["yx"]!.GetValue<float>(), o["yy"]!.GetValue<float>(), o["yz"]!.GetValue<float>()),
                    new Vector3(o["zx"]!.GetValue<float>(), o["zy"]!.GetValue<float>(), o["zz"]!.GetValue<float>())));
            }
            if (t == typeof(Aabb))
            {
                var o = node.AsObject();
                return DecodeResult.Ok(new Aabb(new Vector3(o["px"]!.GetValue<float>(), o["py"]!.GetValue<float>(), o["pz"]!.GetValue<float>()),
                    new Vector3(o["sx"]!.GetValue<float>(), o["sy"]!.GetValue<float>(), o["sz"]!.GetValue<float>())));
            }

            if (t.IsArray)
            {
                if (node is not JsonArray ja) return DecodeResult.Fail("array payload");
                var elem = t.GetElementType()!;
                var arr = existing as Array;
                if (arr == null || arr.Length != ja.Count) arr = Array.CreateInstance(elem, ja.Count);
                for (var i = 0; i < ja.Count; i++)
                {
                    var cur = arr.Length > i ? arr.GetValue(i) : null;
                    var d = DecodeValue(ja[i], elem, refs, cur);
                    if (!d.Success) return d;
                    arr.SetValue(d.Value, i);
                }
                return DecodeResult.Ok(arr);
            }

            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                var args = t.GetGenericArguments();
                if (node is not JsonArray jarr) return DecodeResult.Fail($"{t.Name} payload is not an array");
                if (def == typeof(List<>) || def == typeof(HashSet<>) || def == typeof(Queue<>) || def == typeof(Stack<>))
                {
                    var elem = args[0];
                    var items = new List<object?>(jarr.Count);
                    foreach (var item in jarr)
                    {
                        var d = DecodeValue(item, elem, refs, null);
                        if (!d.Success) return d;
                        items.Add(d.Value);
                    }
                    if (def == typeof(Queue<>))
                    {
                        var q = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elem))!;
                        foreach (var item in items) q.Add(item);
                        var queue = Activator.CreateInstance(t)!;
                        for (var i = 0; i < q.Count; i++)
                        {
                            t.GetMethod("Enqueue")!.Invoke(queue, new[] { q[i] });
                        }
                        return DecodeResult.Ok(queue);
                    }
                    if (def == typeof(Stack<>))
                    {
                        // Stack<T> JSON order is enumeration order (top first); push reversed.
                        var stack = Activator.CreateInstance(t)!;
                        var push = t.GetMethod("Push")!;
                        for (var i = items.Count - 1; i >= 0; i--) push.Invoke(stack, new[] { items[i] });
                        return DecodeResult.Ok(stack);
                    }
                    if (existing != null)
                    {
                        var clear = t.GetMethod("Clear")!;
                        clear.Invoke(existing, null);
                        if (def == typeof(HashSet<>))
                        {
                            var add = t.GetMethod("Add")!;
                            foreach (var item in items) add.Invoke(existing, new[] { item });
                        }
                        else
                        {
                            var list = (IList)existing;
                            foreach (var item in items) list.Add(item);
                        }
                        return DecodeResult.Ok(existing);
                    }
                    var created = Activator.CreateInstance(t)!;
                    if (def == typeof(HashSet<>))
                    {
                        var add = t.GetMethod("Add")!;
                        foreach (var item in items) add.Invoke(created, new[] { item });
                    }
                    else
                    {
                        var list = (IList)created;
                        foreach (var item in items) list.Add(item);
                    }
                    return DecodeResult.Ok(created);
                }
                if (def == typeof(Dictionary<,>))
                {
                    var kt = args[0]; var vt = args[1];
                    var dict = existing as IDictionary ?? (IDictionary)Activator.CreateInstance(t)!;
                    dict.Clear();
                    foreach (var entry in jarr)
                    {
                        if (entry is not JsonArray pair || pair.Count != 2) return DecodeResult.Fail("dict entry");
                        var kd = DecodeValue(pair[0], kt, refs, null);
                        var vd = DecodeValue(pair[1], vt, refs, null);
                        if (!kd.Success) return kd;
                        if (!vd.Success) return vd;
                        dict[kd.Value!] = vd.Value;
                    }
                    return DecodeResult.Ok(dict);
                }
                return DecodeResult.Fail($"unsupported generic {t.Name}");
            }

            if (t.IsValueType)
            {
                if (node is not JsonObject so) return DecodeResult.Fail($"{t.Name} payload is not an object");
                var boxed = existing != null ? existing : Activator.CreateInstance(t)!;
                foreach (var pair in so)
                {
                    var field = FindField(t, pair.Key);
                    if (field == null) { refs?.Warnings.Add($"unknown field {t.Name}.{pair.Key}"); continue; }
                    var d = DecodeValue(pair.Value, field.FieldType, refs, field.GetValue(boxed));
                    if (!d.Success) return d;
                    field.SetValue(boxed, d.Value);
                }
                return DecodeResult.Ok(boxed);
            }

            if (node is not JsonObject o2) return DecodeResult.Fail($"{t.Name} payload is not an object");
            object instance;
            if (existing != null && existing.GetType() == t) instance = existing;
            else instance = RuntimeHelpers.GetUninitializedObject(t);
            foreach (var pair in o2)
            {
                var field = FindField(t, pair.Key);
                if (field == null) { refs?.Warnings.Add($"unknown field {t.Name}.{pair.Key}"); continue; }
                object? current = null;
                try { current = field.GetValue(instance); } catch { }
                var d = DecodeValue(pair.Value, field.FieldType, refs, current);
                if (!d.Success) return d;
                if (field.FieldType.IsValueType || d.Value == null || !ReferenceEquals(d.Value, current) || field.IsInitOnly)
                {
                    try { field.SetValue(instance, d.Value); }
                    catch (Exception ex) { refs?.Warnings.Add($"set {t.Name}.{field.Name}: {ex.Message}"); }
                }
            }
            return DecodeResult.Ok(instance);
        }
        catch (Exception ex)
        {
            return DecodeResult.Fail($"{ex.GetType().Name}: {ex.Message}");
        }
    }
}

/// <summary>Deterministic configuration-reference candidate list for one actor: the
/// ActorDefinition graph followed by every component's object graph. Config references
/// (ShootDefinition/ProjectileDefinition/WalkDefinition) are stored as indices so the
/// restored actor resolves the SAME instances its freshly spawned components hold.</summary>
internal sealed class ActorStateRefRegistry
{
    private static readonly ConditionalWeakTable<object, List<object>> DefinitionCache = new();
    public List<object> All { get; } = new();
    public List<object> ComponentList { get; } = new();
    private readonly Dictionary<object, int> _index = new(ReferenceEqualityComparer.Instance);
    public List<string> MissingRefs { get; } = new();
    public List<string> Warnings { get; } = new();

    public static ActorStateRefRegistry Build(object? definition, IEnumerable<object?> components)
    {
        var registry = new ActorStateRefRegistry();
        var compList = new List<object>();
        foreach (var component in components)
            if (component != null) compList.Add(component);
        registry.ComponentList.AddRange(compList);
        if (definition != null)
        {
            var defList = DefinitionCache.GetValue(definition, key => BuildConfigGraph(key));
            foreach (var item in defList) registry.Add(item);
        }
        foreach (var component in compList)
        {
            if (ActorStateCodecV1125.IsConfigRefType(component.GetType())) registry.Add(component);
            foreach (var field in ActorStateCodecV1125.OrderedFields(component.GetType()))
            {
                object? value;
                try { value = field.GetValue(component); } catch { continue; }
                if (value == null) continue;
                if (ActorStateCodecV1125.IsConfigRefType(value.GetType()))
                {
                    foreach (var item in BuildConfigGraph(value)) registry.Add(item);
                }
            }
        }
        return registry;
    }

    public bool TryGetComponentIndex(object component, out int index)
    {
        index = ComponentList.IndexOf(component);
        return index >= 0;
    }

    public object? ResolveComponent(int index, Type expected)
    {
        if (index < 0 || index >= ComponentList.Count) return null;
        var item = ComponentList[index];
        return expected.IsInstanceOfType(item) ? item : null;
    }

    private static List<object> BuildConfigGraph(object root)
    {
        var result = new List<object>();
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Visit(root, result, visited, 0);
        return result;
    }

    private static void Visit(object? value, List<object> result, HashSet<object> visited, int depth)
    {
        if (value == null || depth > 8) return;
        var t = value.GetType();
        if (value is string || t.IsPrimitive || t.IsEnum || value is GodotObject || value is Delegate ||
            value is ActorInstance || value is IActorHost || value is IActorComponent || value is Actor) return;
        if (value is IEnumerable enumerable && value is not string)
        {
            if (!visited.Add(value)) return;
            foreach (var item in enumerable) Visit(item, result, visited, depth + 1);
            return;
        }
        if (!t.IsClass) return;
        if (!visited.Add(value)) return;
        if (ActorStateCodecV1125.IsConfigRefType(t))
        {
            result.Add(value);
        }
        var ns = t.Namespace ?? string.Empty;
        if (!ns.StartsWith("PVZGodotZP", StringComparison.Ordinal)) return;
        if (value is IActorComponent || value is ActorInstance || value is Actor || value is GodotObject) return;
        foreach (var field in ActorStateCodecV1125.OrderedFields(t))
        {
            object? fv;
            try { fv = field.GetValue(value); } catch { continue; }
            Visit(fv, result, visited, depth + 1);
        }
        foreach (var prop in t.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                     .Where(p => p.GetIndexParameters().Length == 0 && p.GetMethod != null)
                     .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            object? pv;
            try { if (prop.PropertyType.IsByRefLike) continue; pv = prop.GetValue(value); } catch { continue; }
            Visit(pv, result, visited, depth + 1);
        }
    }

    private void Add(object item)
    {
        if (_index.ContainsKey(item)) return;
        _index[item] = All.Count;
        All.Add(item);
    }

    public bool TryGetIndex(object value, out int index)
    {
        if (_index.TryGetValue(value, out index)) return true;
        index = -1;
        return false;
    }

    public object? Resolve(int index, Type expected)
    {
        if (index < 0) return null;
        if (index >= All.Count) { Warnings.Add($"config ref index {index} out of range for {expected.Name}"); return null; }
        var item = All[index];
        if (!expected.IsInstanceOfType(item)) { Warnings.Add($"config ref index {index} type {item.GetType().Name} is not {expected.Name}"); return null; }
        return item;
    }
}

/// <summary>Node/color/vector JSON helpers shared by the actor-state snapshot code (main project).</summary>
internal static class ActorStateCodecV1125Encode
{
    public static JsonObject NodeProps(Node2D n)
    {
        var o = new JsonObject
        {
            ["position"] = Vector2(n.Position),
            ["rotation"] = n.Rotation,
            ["scale"] = Vector2(n.Scale),
            ["skew"] = n.Skew,
            ["visible"] = n.Visible,
            ["modulate"] = Color(n.Modulate),
            ["selfModulate"] = Color(n.SelfModulate),
            ["zIndex"] = n.ZIndex,
            ["zAsRelative"] = n.ZAsRelative,
            ["name"] = n.Name.ToString(),
        };
        return o;
    }

    public static void ApplyNodeProps(Node2D n, JsonObject o)
    {
        if (o["position"] is JsonObject p) n.Position = ReadVector2(p);
        if (o["rotation"] is JsonValue r) n.Rotation = r.GetValue<float>();
        if (o["scale"] is JsonObject sc) n.Scale = ReadVector2(sc);
        if (o["skew"] is JsonValue sk) n.Skew = sk.GetValue<float>();
        if (o["visible"] is JsonValue v) n.Visible = v.GetValue<bool>();
        if (o["modulate"] is JsonObject mo) n.Modulate = ReadColor(mo);
        if (o["selfModulate"] is JsonObject so) n.SelfModulate = ReadColor(so);
        if (o["zIndex"] is JsonValue zi) n.ZIndex = zi.GetValue<int>();
        if (o["zAsRelative"] is JsonValue za) n.ZAsRelative = za.GetValue<bool>();
        if (o["name"] is JsonValue nm && nm.TryGetValue<string>(out var savedName) && savedName.Length > 0 &&
            !string.IsNullOrEmpty(n.Name.ToString()))
        {
            try { n.Name = savedName; } catch { }
        }
    }

    public static JsonObject Vector2(Vector2 v) => new() { ["x"] = v.X, ["y"] = v.Y };
    public static JsonObject Vector3(Vector3 v) => new() { ["x"] = v.X, ["y"] = v.Y, ["z"] = v.Z };
    public static JsonObject Color(Color c) => new() { ["r"] = c.R, ["g"] = c.G, ["b"] = c.B, ["a"] = c.A };
    public static JsonObject Transform2D(Transform2D t) => new()
    {
        ["xx"] = t.X.X, ["xy"] = t.X.Y, ["yx"] = t.Y.X, ["yy"] = t.Y.Y, ["ox"] = t.Origin.X, ["oy"] = t.Origin.Y,
    };
    public static Vector2 ReadVector2(JsonObject o) => new(o["x"]?.GetValue<float>() ?? 0f, o["y"]?.GetValue<float>() ?? 0f);
    public static Vector3 ReadVector3(JsonObject o) => new(o["x"]?.GetValue<float>() ?? 0f, o["y"]?.GetValue<float>() ?? 0f, o["z"]?.GetValue<float>() ?? 0f);
    public static Color ReadColor(JsonObject o) => new(o["r"]?.GetValue<float>() ?? 1f, o["g"]?.GetValue<float>() ?? 1f, o["b"]?.GetValue<float>() ?? 1f, o["a"]?.GetValue<float>() ?? 1f);
    public static Transform2D ReadTransform2D(JsonObject o) => new(
        new Vector2(o["xx"]?.GetValue<float>() ?? 1f, o["xy"]?.GetValue<float>() ?? 0f),
        new Vector2(o["yx"]?.GetValue<float>() ?? 0f, o["yy"]?.GetValue<float>() ?? 1f),
        new Vector2(o["ox"]?.GetValue<float>() ?? 0f, o["oy"]?.GetValue<float>() ?? 0f));
}

/// <summary>
/// v1.2.5 fix-tunnel-particles: complete runtime state of an attached ParticleEffectNode.
/// Captures/restores ParticleEffectState (definition identity, emitters incl. on-demand
/// cross-fade target emitters, all live particles with their arrays and cross-fade/owner
/// references, RNG state, next particle uid, counters, center/scale, Updates/Finished/
/// HasPresentedFirstFrame) plus the node's spawn tick, accumulator, tick-driven flag,
/// manual-step flag and node properties. Restore is in place on the node's freshly created
/// state (same ParticleCatalog definition) and never steps or re-simulates particles.
/// </summary>
internal static class ActorParticleFxV1125
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Type RuntimeType = typeof(ParticleEffectState).GetNestedType("ParticleRuntime", BindingFlags.NonPublic)!;
    private static readonly Type EmitterType = typeof(ParticleEffectState).GetNestedType("EmitterState", BindingFlags.NonPublic)!;

    private static JsonNode FloatNode(float f)
    {
        if (float.IsFinite(f)) return JsonValue.Create(f)!;
        return JsonValue.Create(float.IsNaN(f) ? "NaN" : (f > 0f ? "Infinity" : "-Infinity"))!;
    }

    internal static float ReadFloatValue(JsonNode? node) => ReadFloat(node);

    private static float ReadFloat(JsonNode? node)
    {
        if (node is JsonValue v)
        {
            if (v.TryGetValue<float>(out var f)) return f;
            if (v.TryGetValue<double>(out var d)) return (float)d;
            if (v.TryGetValue<string>(out var s))
                return s == "NaN" ? float.NaN : s.StartsWith("-") ? float.NegativeInfinity : float.PositiveInfinity;
        }
        return 0f;
    }

    private static double ReadDouble(JsonNode? node)
    {
        if (node is JsonValue v)
        {
            if (v.TryGetValue<double>(out var d)) return d;
            if (v.TryGetValue<long>(out var l)) return l;
        }
        return 0d;
    }

    private static JsonArray FloatArray(float[]? arr)
    {
        var a = new JsonArray();
        if (arr != null) foreach (var f in arr) a.Add(FloatNode(f));
        return a;
    }

    private static JsonArray IntArray(float[]? arr)
    {
        var a = new JsonArray();
        if (arr != null) foreach (var f in arr) a.Add(FloatNode(f));
        return a;
    }

    private static void ReadFloatArrayInto(JsonNode? node, float[]? target)
    {
        if (target == null || node is not JsonArray a) return;
        for (var i = 0; i < target.Length && i < a.Count; i++) target[i] = ReadFloat(a[i]);
    }

    private static object GetField(object target, string name) =>
        target.GetType().GetField(name, Flags)!.GetValue(target)!;

    private static void SetField(object target, string name, object? value) =>
        target.GetType().GetField(name, Flags)!.SetValue(target, value);

    private static object GetAuto(object target, string propertyName) =>
        target.GetType().GetField("<" + propertyName + ">k__BackingField", Flags)!.GetValue(target)!;

    private static void SetAuto(object target, string propertyName, object? value) =>
        target.GetType().GetField("<" + propertyName + ">k__BackingField", Flags)!.SetValue(target, value);

    // ------------------------------------------------------------ ParticleEffectState

    public static JsonObject CaptureState(ParticleEffectState? state, List<string> warnings)
    {
        var root = new JsonObject();
        if (state == null) { root["missing"] = true; return root; }
        var definition = state.Definition;
        root["definition"] = definition.Name;
        root["centerX"] = FloatNode((float)GetAuto(state, "CenterX"));
        root["centerY"] = FloatNode((float)GetAuto(state, "CenterY"));
        root["scaleOverride"] = FloatNode((float)GetAuto(state, "ScaleOverride"));
        root["updates"] = (int)GetAuto(state, "Updates");
        root["finished"] = (bool)GetAuto(state, "Finished");
        root["hasPresentedFirstFrame"] = (bool)GetAuto(state, "HasPresentedFirstFrame");
        root["nextParticleUid"] = (int)GetField(state, "_nextParticleUid");
        var rng = GetField(state, "_rng");
        if (ActorStateCodecV1125.TryEncodeValue(rng, typeof(Mt19937), null, null, 0, out var rngNode) && rngNode != null)
            root["rng"] = rngNode;
        else warnings.Add("particle state: Mt19937 encode failed");

        var emitters = (IList)GetField(state, "_emitters");
        var emitterList = new List<object>();
        foreach (var e in emitters) emitterList.Add(e);
        var particleLoc = new Dictionary<object, (int Emitter, int Particle)>(ReferenceEqualityComparer.Instance);
        var particleLists = new List<IList>();
        for (var ei = 0; ei < emitterList.Count; ei++)
        {
            var list = (IList)GetField(emitterList[ei], "Particles");
            particleLists.Add(list);
            for (var pi = 0; pi < list.Count; pi++) particleLoc[list[pi]!] = (ei, pi);
        }

        JsonObject CaptureParticle(object p)
        {
            var po = new JsonObject
            {
                ["x"] = FloatNode((float)GetField(p, "X")),
                ["y"] = FloatNode((float)GetField(p, "Y")),
                ["vx"] = FloatNode((float)GetField(p, "VX")),
                ["vy"] = FloatNode((float)GetField(p, "VY")),
                ["spin"] = FloatNode((float)GetField(p, "Spin")),
                ["spinVelocity"] = FloatNode((float)GetField(p, "SpinVelocity")),
                ["duration"] = (int)GetField(p, "Duration"),
                ["age"] = (int)GetField(p, "Age"),
                ["timeValue"] = FloatNode((float)GetField(p, "TimeValue")),
                ["lastTimeValue"] = FloatNode((float)GetField(p, "LastTimeValue")),
                ["animationTime"] = FloatNode((float)GetField(p, "AnimationTime")),
                ["imageFrame"] = (int)GetField(p, "ImageFrame"),
                ["shakeId"] = (long)(uint)GetField(p, "ShakeId"),
                ["crossFadeDuration"] = (int)GetField(p, "CrossFadeDuration"),
                ["deleted"] = (bool)GetField(p, "Deleted"),
                ["interp"] = FloatArray((float[])GetField(p, "Interp")),
                ["fieldInterpX"] = FloatArray((float[])GetField(p, "FieldInterpX")),
                ["fieldInterpY"] = FloatArray((float[])GetField(p, "FieldInterpY")),
            };
            if (GetField(p, "Owner") is { } owner && particleLoc.TryGetValue(owner, out var own))
                po["owner"] = new JsonArray(own.Emitter, own.Particle);
            else po["owner"] = null;
            if (GetField(p, "CrossFadeSource") is { } source)
            {
                if (particleLoc.TryGetValue(source, out var src))
                    po["crossFadeSource"] = new JsonArray(src.Emitter, src.Particle);
                else
                {
                    // The source was compacted out of its list; keep the detached runtime object
                    // (owner emitter index included) so rendering can still interpolate it.
                    warnings.Add("particle state: cross-fade source is not in any live emitter list; captured inline");
                    po["crossFadeSourceInline"] = CaptureParticle(source);
                    if (GetField(source, "Owner") is { } srcOwner && emitterList.IndexOf(srcOwner) is var soi && soi >= 0)
                        po["crossFadeSourceOwnerEmitter"] = soi;
                }
            }
            else po["crossFadeSource"] = null;
            return po;
        }

        var emittersArray = new JsonArray();
        for (var ei = 0; ei < emitterList.Count; ei++)
        {
            var e = emitterList[ei];
            var def = (ParticleEmitterDefinition)GetField(e, "Def");
            var defIndex = -1;
            for (var di = 0; di < definition.Emitters.Count; di++)
                if (ReferenceEquals(definition.Emitters[di], def)) { defIndex = di; break; }
            var eo = new JsonObject
            {
                ["defName"] = def.Name ?? string.Empty,
                ["defIndex"] = defIndex,
                ["centerX"] = FloatNode((float)GetField(e, "CenterX")),
                ["centerY"] = FloatNode((float)GetField(e, "CenterY")),
                ["age"] = (int)GetField(e, "Age"),
                ["duration"] = (int)GetField(e, "Duration"),
                ["timeValue"] = FloatNode((float)GetField(e, "TimeValue")),
                ["lastTimeValue"] = FloatNode((float)GetField(e, "LastTimeValue")),
                ["spawnAccum"] = FloatNode((float)GetField(e, "SpawnAccum")),
                ["particlesSpawned"] = (int)GetField(e, "ParticlesSpawned"),
                ["dead"] = (bool)GetField(e, "Dead"),
                ["crossFadeCountDown"] = (int)GetField(e, "CrossFadeCountDown"),
                ["trackInterp"] = FloatArray((float[])GetField(e, "TrackInterp")),
                ["systemFieldInterpX"] = FloatArray((float[])GetField(e, "SystemFieldInterpX")),
                ["systemFieldInterpY"] = FloatArray((float[])GetField(e, "SystemFieldInterpY")),
            };
            if (GetField(e, "CrossFadeTarget") is { } target && emitterList.IndexOf(target) is var ti && ti >= 0)
                eo["crossFadeTarget"] = ti;
            else eo["crossFadeTarget"] = -1;
            var pa = new JsonArray();
            var particles = particleLists[ei];
            foreach (var p in particles) pa.Add(CaptureParticle(p!));
            eo["particles"] = pa;
            emittersArray.Add(eo);
        }
        root["emitters"] = emittersArray;
        return root;
    }

    public static bool RestoreState(ParticleEffectState state, JsonObject saved, List<string> warnings)
    {
        try
        {
            if (saved["missing"]?.GetValue<bool>() == true) return true;
            var definition = state.Definition;
            var savedDef = saved["definition"]?.GetValue<string>() ?? string.Empty;
            if (!string.Equals(definition.Name, savedDef, StringComparison.Ordinal))
            {
                warnings.Add($"particle state definition mismatch: saved '{savedDef}' current '{definition.Name}'");
                return false;
            }

            // RNG (restore in place: the fresh state's Mt19937 object is kept).
            if (saved["rng"] is JsonNode rngNode)
            {
                var rng = (Mt19937)GetField(state, "_rng");
                var decoded = ActorStateCodecV1125.DecodeValue(rngNode, typeof(Mt19937), null, rng);
                if (!decoded.Success) { warnings.Add("particle rng restore failed: " + decoded.Error); return false; }
            }
            SetField(state, "_nextParticleUid", saved["nextParticleUid"]?.GetValue<int>() ?? 0);
            SetAuto(state, "CenterX", ReadFloat(saved["centerX"]));
            SetAuto(state, "CenterY", ReadFloat(saved["centerY"]));
            SetAuto(state, "ScaleOverride", ReadFloat(saved["scaleOverride"]));
            SetAuto(state, "Updates", saved["updates"]?.GetValue<int>() ?? 0);
            SetAuto(state, "Finished", saved["finished"]?.GetValue<bool>() ?? false);
            SetAuto(state, "HasPresentedFirstFrame", saved["hasPresentedFirstFrame"]?.GetValue<bool>() ?? false);

            var emitters = (IList)GetField(state, "_emitters");
            emitters.Clear();
            var savedEmitters = saved["emitters"] as JsonArray ?? new JsonArray();
            var createdEmitters = new List<object>();
            var createdParticles = new List<List<object>>();
            var targetIndices = new List<int>();
            foreach (var en in savedEmitters)
            {
                if (en is not JsonObject eo) return false;
                var defName = eo["defName"]?.GetValue<string>() ?? string.Empty;
                var defIndex = eo["defIndex"]?.GetValue<int>() ?? -1;
                ParticleEmitterDefinition? edef = null;
                if (defIndex >= 0 && defIndex < definition.Emitters.Count &&
                    string.Equals(definition.Emitters[defIndex].Name ?? string.Empty, defName, StringComparison.Ordinal))
                    edef = definition.Emitters[defIndex];
                if (edef == null)
                    foreach (var candidate in definition.Emitters)
                        if (string.Equals(candidate.Name ?? string.Empty, defName, StringComparison.Ordinal)) { edef = candidate; break; }
                if (edef == null)
                {
                    warnings.Add($"particle emitter definition '{defName}' (index {defIndex}) not found in '{definition.Name}'");
                    return false;
                }
                var em = Activator.CreateInstance(EmitterType, true)!;
                SetField(em, "Def", edef);
                SetField(em, "CenterX", ReadFloat(eo["centerX"]));
                SetField(em, "CenterY", ReadFloat(eo["centerY"]));
                SetField(em, "Age", eo["age"]?.GetValue<int>() ?? -1);
                SetField(em, "Duration", eo["duration"]?.GetValue<int>() ?? 0);
                SetField(em, "TimeValue", ReadFloat(eo["timeValue"]));
                SetField(em, "LastTimeValue", ReadFloat(eo["lastTimeValue"]));
                SetField(em, "SpawnAccum", ReadFloat(eo["spawnAccum"]));
                SetField(em, "ParticlesSpawned", eo["particlesSpawned"]?.GetValue<int>() ?? 0);
                SetField(em, "Dead", eo["dead"]?.GetValue<bool>() ?? false);
                SetField(em, "CrossFadeCountDown", eo["crossFadeCountDown"]?.GetValue<int>() ?? 0);
                ReadFloatArrayInto(eo["trackInterp"], (float[])GetField(em, "TrackInterp"));
                ReadFloatArrayInto(eo["systemFieldInterpX"], (float[])GetField(em, "SystemFieldInterpX"));
                ReadFloatArrayInto(eo["systemFieldInterpY"], (float[])GetField(em, "SystemFieldInterpY"));
                targetIndices.Add(eo["crossFadeTarget"]?.GetValue<int>() ?? -1);
                var plist = (IList)GetField(em, "Particles");
                var created = new List<object>();
                if (eo["particles"] is JsonArray pa)
                {
                    foreach (var pn in pa)
                    {
                        if (pn is not JsonObject po) continue;
                        var p = Activator.CreateInstance(RuntimeType, true)!;
                        SetField(p, "X", ReadFloat(po["x"]));
                        SetField(p, "Y", ReadFloat(po["y"]));
                        SetField(p, "VX", ReadFloat(po["vx"]));
                        SetField(p, "VY", ReadFloat(po["vy"]));
                        SetField(p, "Spin", ReadFloat(po["spin"]));
                        SetField(p, "SpinVelocity", ReadFloat(po["spinVelocity"]));
                        SetField(p, "Duration", po["duration"]?.GetValue<int>() ?? 0);
                        SetField(p, "Age", po["age"]?.GetValue<int>() ?? 0);
                        SetField(p, "TimeValue", ReadFloat(po["timeValue"]));
                        SetField(p, "LastTimeValue", ReadFloat(po["lastTimeValue"]));
                        SetField(p, "AnimationTime", ReadFloat(po["animationTime"]));
                        SetField(p, "ImageFrame", po["imageFrame"]?.GetValue<int>() ?? 0);
                        SetField(p, "ShakeId", unchecked((uint)(po["shakeId"]?.GetValue<long>() ?? 0)));
                        SetField(p, "CrossFadeDuration", po["crossFadeDuration"]?.GetValue<int>() ?? 0);
                        SetField(p, "Deleted", po["deleted"]?.GetValue<bool>() ?? false);
                        ReadFloatArrayInto(po["interp"], (float[])GetField(p, "Interp"));
                        ReadFloatArrayInto(po["fieldInterpX"], (float[])GetField(p, "FieldInterpX"));
                        ReadFloatArrayInto(po["fieldInterpY"], (float[])GetField(p, "FieldInterpY"));
                        plist.Add(p);
                        created.Add(p);
                    }
                }
                emitters.Add(em);
                createdEmitters.Add(em);
                createdParticles.Add(created);
            }

            // Second pass: cross references (owner, cross-fade source/target).
            for (var ei = 0; ei < createdEmitters.Count; ei++)
            {
                var e = createdEmitters[ei];
                var ti = targetIndices[ei];
                SetField(e, "CrossFadeTarget", ti >= 0 && ti < createdEmitters.Count ? createdEmitters[ti] : null);
                if (savedEmitters[ei] is not JsonObject eo || eo["particles"] is not JsonArray pa) continue;
                for (var pi = 0; pi < createdParticles[ei].Count && pi < pa.Count; pi++)
                {
                    if (pa[pi] is not JsonObject po) continue;
                    var p = createdParticles[ei][pi];
                    if (po["owner"] is JsonArray own && own.Count == 2)
                    {
                        var oi = own[0]!.GetValue<int>();
                        SetField(p, "Owner", oi >= 0 && oi < createdEmitters.Count ? createdEmitters[oi] : null);
                    }
                    if (po["crossFadeSource"] is JsonArray src && src.Count == 2)
                    {
                        var si = src[0]!.GetValue<int>();
                        var spi = src[1]!.GetValue<int>();
                        SetField(p, "CrossFadeSource",
                            si >= 0 && si < createdParticles.Count && spi >= 0 && spi < createdParticles[si].Count
                                ? createdParticles[si][spi] : null);
                    }
                    else if (po["crossFadeSourceInline"] is JsonObject inline)
                    {
                        var detached = Activator.CreateInstance(RuntimeType, true)!;
                        SetField(detached, "X", ReadFloat(inline["x"]));
                        SetField(detached, "Y", ReadFloat(inline["y"]));
                        SetField(detached, "VX", ReadFloat(inline["vx"]));
                        SetField(detached, "VY", ReadFloat(inline["vy"]));
                        SetField(detached, "Spin", ReadFloat(inline["spin"]));
                        SetField(detached, "SpinVelocity", ReadFloat(inline["spinVelocity"]));
                        SetField(detached, "Duration", inline["duration"]?.GetValue<int>() ?? 0);
                        SetField(detached, "Age", inline["age"]?.GetValue<int>() ?? 0);
                        SetField(detached, "TimeValue", ReadFloat(inline["timeValue"]));
                        SetField(detached, "LastTimeValue", ReadFloat(inline["lastTimeValue"]));
                        SetField(detached, "AnimationTime", ReadFloat(inline["animationTime"]));
                        SetField(detached, "ImageFrame", inline["imageFrame"]?.GetValue<int>() ?? 0);
                        SetField(detached, "ShakeId", unchecked((uint)(inline["shakeId"]?.GetValue<long>() ?? 0)));
                        SetField(detached, "CrossFadeDuration", inline["crossFadeDuration"]?.GetValue<int>() ?? 0);
                        SetField(detached, "Deleted", inline["deleted"]?.GetValue<bool>() ?? false);
                        ReadFloatArrayInto(inline["interp"], (float[])GetField(detached, "Interp"));
                        ReadFloatArrayInto(inline["fieldInterpX"], (float[])GetField(detached, "FieldInterpX"));
                        ReadFloatArrayInto(inline["fieldInterpY"], (float[])GetField(detached, "FieldInterpY"));
                        var soi = po["crossFadeSourceOwnerEmitter"]?.GetValue<int>() ?? -1;
                        SetField(detached, "Owner", soi >= 0 && soi < createdEmitters.Count ? createdEmitters[soi] : null);
                        SetField(p, "CrossFadeSource", detached);
                    }
                    else SetField(p, "CrossFadeSource", null);
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            warnings.Add("particle state restore failed: " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
    }

    // ------------------------------------------------------------ ParticleEffectNode

    public static JsonNode? CaptureNodeFx(ParticleEffectNode node, List<string> warnings)
    {
        try
        {
            var fx = new JsonObject
            {
                ["kind"] = "particle",
                // v1.3.1: the node snapshot is derived presentation and no longer captured.
                ["nodeFields"] = new JsonObject
                {
                    ["_spawnHostTick"] = (int)GetField(node, "_spawnHostTick"),
                    ["_accumulator"] = (double)GetField(node, "_accumulator"),
                    ["_tickDriven"] = (bool)GetField(node, "_tickDriven"),
                    ["manualStep"] = node.ManualStep,
                },
                ["state"] = CaptureState(node.State, warnings),
            };
            // names carry ephemeral ordinals (ParticleEffect_digger_tunnel_0/1): not saved/compared
            if (fx["node"] is JsonObject np) np.Remove("name");
            return fx;
        }
        catch (Exception ex)
        {
            warnings.Add("capture ParticleEffectNode failed: " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    public static bool RestoreNodeFx(ParticleEffectNode node, JsonObject fx, IActorHost realHost, List<string> warnings)
    {
        try
        {
            if (fx["state"] is not JsonObject stateJson) { warnings.Add("particle node fx has no state"); return false; }
            var state = node.State;
            var savedDef = stateJson["definition"]?.GetValue<string>() ?? string.Empty;
            if (state == null || !string.Equals(state.Definition.Name, savedDef, StringComparison.Ordinal))
            {
                if (!ParticleCatalog.TryGet(savedDef, out var def))
                {
                    warnings.Add($"particle definition '{savedDef}' not found for attached node restore");
                    return false;
                }
                state = new ParticleEffectState(def, ReadFloat(stateJson["centerX"]), ReadFloat(stateJson["centerY"]), 1u);
                typeof(ParticleEffectNode).GetField("_state", Flags)?.SetValue(node, state);
            }
            if (!RestoreState(state, stateJson, warnings)) return false;
            if (fx["nodeFields"] is JsonObject nf)
            {
                typeof(ParticleEffectNode).GetField("_spawnHostTick", Flags)?.SetValue(node, nf["_spawnHostTick"]?.GetValue<int>() ?? 0);
                typeof(ParticleEffectNode).GetField("_accumulator", Flags)?.SetValue(node, ReadDouble(nf["_accumulator"]));
                typeof(ParticleEffectNode).GetField("_tickDriven", Flags)?.SetValue(node, nf["_tickDriven"]?.GetValue<bool>() ?? true);
                node.ManualStep = nf["manualStep"]?.GetValue<bool>() ?? false;
            }
            typeof(ParticleEffectNode).GetField("_host", Flags)?.SetValue(node, realHost);
            // v1.3.1 v131-resume-generic: attached ParticleEffectNode { position, zIndex, visible,
            // rotation, scale, modulate, selfModulate, zAsRelative } is DERIVED from the generic
            // particle state (and the state-driven node creation). The saved fx["node"] snapshot
            // is never applied; a polluted visible=false/zIndex stays without effect.
            typeof(ParticleEffectNode).GetMethod("QueueAllRedraw", Flags)?.Invoke(node, null);
            node.QueueRedraw();
            return true;
        }
        catch (Exception ex)
        {
            warnings.Add("restore ParticleEffectNode failed: " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
    }
}
