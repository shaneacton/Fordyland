using UnityEngine;

/// <summary>
/// An Xbox controller (or any XInput pad), read through the "Pad ..." axes in ProjectSettings/InputManager.asset
/// (Windows layout: left stick axes 1-2, right stick 4-5, D-pad 6-7, triggers 9-10) and joystick buttons.
///
/// Left stick: move in the 3D view (as W/A/S/D). D-pad left/right, right stick left/right, or LB/RB: along the side
/// view, through the 4th dimension (as Z/X). D-pad up/down does nothing in play, at the owner's word.
/// A: jump (as Space). X: the tail whip (as E). Start or View: the level picker (as Tab). In the picker: up/down picks, A plays, B goes back.
/// The keyboard keeps working alongside it; the two add up.
/// </summary>
public static class Pad
{
    const KeyCode A = KeyCode.JoystickButton0, B = KeyCode.JoystickButton1, X = KeyCode.JoystickButton2;
    const KeyCode LB = KeyCode.JoystickButton4, RB = KeyCode.JoystickButton5;
    const KeyCode View = KeyCode.JoystickButton6, Start = KeyCode.JoystickButton7;

    static float Axis(string name) { return Input.GetAxisRaw(name); }

    /// <summary>The move stick, forward is +y, keeping how far the stick is pushed.</summary>
    public static Vector2 Move
    {
        get
        {
            Vector2 m = new Vector2(Axis("Pad Left X"), -Axis("Pad Left Y")); // the stick's up reads negative
            return m.sqrMagnitude > 1 ? m.normalized : m;
        }
    }

    /// <summary>Along the 4th dimension: D-pad or right stick across, or the bumpers. +1 is X's way, -1 is Z's.</summary>
    public static float Q
    {
        get
        {
            float q = Axis("Pad Right X") + Axis("Pad Dpad X");
            if (Input.GetKey(RB)) q += 1;
            if (Input.GetKey(LB)) q -= 1;
            return Mathf.Clamp(q, -1, 1);
        }
    }

    public static bool JumpHeld { get { return Input.GetKey(A); } }
    public static bool JumpPressed { get { return Input.GetKeyDown(A); } }
    public static bool WhipPressed { get { return Input.GetKeyDown(X); } }
    public static bool MenuPressed { get { return Input.GetKeyDown(Start) || Input.GetKeyDown(View); } }
    public static bool BackPressed { get { return Input.GetKeyDown(B); } }
    public static bool ChoosePressed { get { return Input.GetKeyDown(A); } }

    // up and down in a menu, once per push of the stick or D-pad
    static int lastVertical, lastFrame = -1, stepThisFrame;

    /// <summary>-1 for one step up, +1 for one step down, 0 otherwise. Holding the stick does not repeat.</summary>
    public static int MenuStep
    {
        get
        {
            if (lastFrame == Time.frameCount) return stepThisFrame;
            lastFrame = Time.frameCount;
            float v = -Axis("Pad Left Y") + Axis("Pad Dpad Y"); // up positive
            int now = v > 0.5f ? -1 : v < -0.5f ? 1 : 0;
            stepThisFrame = now != lastVertical ? now : 0;
            lastVertical = now;
            return stepThisFrame;
        }
    }
}
