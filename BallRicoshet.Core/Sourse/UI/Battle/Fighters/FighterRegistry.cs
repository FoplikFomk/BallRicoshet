using System;
using System.Collections.Generic;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// ЕДИНОЕ МЕСТО РЕГИСТРАЦИИ БОЙЦОВ.
/// Новый боец: создай XxxDef : FighterDef (+ XxxBot : BotController) и добавь Register(new XxxDef()) ниже.
/// </summary>
public static class FighterRegistry
{
    private static readonly Dictionary<string, FighterDef> Defs = new();

    static FighterRegistry()
    {
        Register(new PruzekDef());
        Register(new BrooksDef());
        Register(new ReikoDef());
    }

    public static void Register(FighterDef def) => Defs[def.Id] = def;

    public static FighterDef Get(string id)
        => Defs.TryGetValue(id, out var d) ? d : throw new ArgumentException($"Боец '{id}' не зарегистрирован");

    public static IEnumerable<FighterDef> All => Defs.Values;
}