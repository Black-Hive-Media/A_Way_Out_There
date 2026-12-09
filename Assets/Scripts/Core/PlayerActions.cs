using UnityEngine.InputSystem;

/// <summary>
/// With several players, each PlayerInput has its own copy of the input actions, paired with that
/// player's devices. An InputActionReference points at the shared asset, so subscribing to it would
/// only hear one player. This resolves the reference to the same action in one player's copy.
/// </summary>
public static class PlayerActions
{
    public static InputAction For(PlayerInput player, InputActionReference reference)
    {
        if (reference == null || reference.action == null)
            return null;
        if (player == null || player.actions == null)
            return reference.action;
        return player.actions.FindAction(reference.action.id) ?? reference.action;
    }
}
