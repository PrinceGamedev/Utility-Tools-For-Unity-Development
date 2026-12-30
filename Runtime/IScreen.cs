using System;

namespace UtilityTools.Motion
{
    /// <summary>
    /// All that the logic of a screen needs to know about how it looks. In Unity this is the <c>MotionPlayer</c>, on a preview page the page itself, so one C# file
    /// with the logic runs in both. Names of states, moments, parts and buttons are the page's.
    /// </summary>
    public interface IScreen
    {
        /// <summary>A button was tapped.</summary>
        event Action<string> Clicked;

        /// <summary>Puts everything in a state, then plays a moment, such as "open".</summary>
        void Show(string state, string moment = null, Action done = null);

        /// <summary>Plays a moment of the current state.</summary>
        void Play(string moment, Action done = null);

        void SetText(string part, string text);

        /// <summary>The numbers a count runs between. The first one shows until the count is played.</summary>
        void SetNumber(string part, float from, float to);
    }
}
