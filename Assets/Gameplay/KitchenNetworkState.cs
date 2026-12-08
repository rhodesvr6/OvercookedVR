using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

internal enum KitchenInputKind : byte { Grab, Move, Release, ToggleLid, Activate, Deactivate }

internal struct KitchenInput : INetworkSerializable
{
    public int Id;
    public KitchenInputKind Kind;
    public Vector3 Position;
    public Quaternion Rotation;

    public bool IsFinite => float.IsFinite(Position.sqrMagnitude) &&
        Mathf.Abs(Quaternion.Dot(Rotation, Rotation) - 1f) < 0.01f;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Id);
        serializer.SerializeValue(ref Kind);
        serializer.SerializeValue(ref Position);
        serializer.SerializeValue(ref Rotation);
    }
}

[Flags]
internal enum KitchenItemFlags : ushort
{
    Destroyed = 1,
    Active = 2,
    Grabbable = 4,
    Prepared = 8,
    IngredientReady = 16,
    OnPan = 32,
    Dirty = 64,
    Spraying = 128
}

internal struct KitchenItemState : INetworkSerializable
{
    public int Id;
    public int Source;
    public ulong Holder;
    public Vector3 Position;
    public Quaternion Rotation;
    public KitchenItemFlags Flags;
    public int VisualState;
    public int Layers;
    public float Progress;
    public float Chopping;

    public bool Has(KitchenItemFlags flag) => (Flags & flag) != 0;

    public bool SameAs(KitchenItemState other) =>
        Flags == other.Flags && Holder == other.Holder && VisualState == other.VisualState && Layers == other.Layers &&
        Mathf.Abs(Progress - other.Progress) < 0.002f && Mathf.Approximately(Chopping, other.Chopping) &&
        (Position - other.Position).sqrMagnitude < 0.000001f && Quaternion.Angle(Rotation, other.Rotation) < 0.2f;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Id);
        serializer.SerializeValue(ref Source);
        serializer.SerializeValue(ref Holder);
        serializer.SerializeValue(ref Position);
        serializer.SerializeValue(ref Rotation);
        serializer.SerializeValue(ref Flags);
        serializer.SerializeValue(ref VisualState);
        serializer.SerializeValue(ref Layers);
        serializer.SerializeValue(ref Progress);
        serializer.SerializeValue(ref Chopping);
    }
}

internal static class KitchenIngredientLayers
{
    internal static int Encode(HashSet<IngredientKind> ingredients)
    {
        int layers = 0;
        foreach (var ingredient in ingredients)
            layers |= 1 << (int)ingredient;
        return layers;
    }

    internal static void Apply(int layers, HashSet<IngredientKind> ingredients)
    {
        ingredients.Clear();
        for (int i = (int)IngredientKind.CookedPatty; i <= (int)IngredientKind.Bun; i++)
            if ((layers & (1 << i)) != 0)
                ingredients.Add((IngredientKind)i);
    }
}
