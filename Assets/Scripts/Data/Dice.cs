using System.Collections.Generic;
using UnityEngine;

public static class Dice
{
    public static int Roll(int sides) => Random.Range(1, sides + 1);

    public static int RollMany(int count, int sides)
    {
        int total = 0;
        for (int i = 0; i < count; i++) total += Roll(sides);
        return total;
    }

    // D&D ability modifier: 10-11 -> 0, 12-13 -> +1, 8-9 -> -1 ...
    public static int Modifier(int score) => Mathf.FloorToInt((score - 10) / 2f);
}

public interface IDefender
{
    int ArmorClass { get; }
}

public static class CombatLog
{
    public const int Max = 8;
    public static readonly List<string> Lines = new List<string>();
    public static void Add(string s)
    {
        Debug.Log(s);
        Lines.Add(s);
        if (Lines.Count > Max) Lines.RemoveAt(0);
    }
}
