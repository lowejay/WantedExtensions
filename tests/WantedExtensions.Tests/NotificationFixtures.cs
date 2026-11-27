using System;

namespace NotificationFixtures
{
    public enum Kind { Center }
    public class OldHud
    {
        public string? Text;
        public int Amount = -1;
        public object? Icon = new object();
        public void ShowMessage(Kind type, string text, int amount = 0, object? icon = null)
        { Text = text; Amount = amount; Icon = icon; }
    }
    public class NewHud
    {
        public string? Text;
        public bool PlaySound;
        public void ShowMessage(Kind type, string text, int amount = 0, object? icon = null, bool playSound = true)
        { Text = text; PlaySound = playSound; }
    }
    public class NewCharacter
    {
        public string? Text;
        public void Message(Kind type, string text, int amount = 0, object? icon = null, bool show = true)
        { Text = text; }
    }
    public class Player : NewCharacter { }
    public class UnrelatedHud
    {
        public bool Called;
        public void ShowMessage(Kind type, string text, DateTime requiredTimestamp) { Called = true; }
    }
    public class BrokenHud
    {
        public void ShowMessage(Kind type, string text) => throw new MissingMethodException("Simulated HUD dependency mismatch");
    }
}
