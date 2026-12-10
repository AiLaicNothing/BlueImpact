using System;
using UnityEngine;

// Shared helpers for cinematics and dialogue.
public static class CinematicUtils
{
    // =========================
    // PLAYER
    // =========================

    public static PlayerControl FindPlayer()
    {
        if (PlayerSpawn_Manager.Instance != null && PlayerSpawn_Manager.Instance.CurrentPlayerControl != null)
        {
            return PlayerSpawn_Manager.Instance.CurrentPlayerControl;
        }

        return UnityEngine.Object.FindFirstObjectByType<PlayerControl>();
    }

    // The character chosen in the character selector (Lune / Solis).
    // Player_Manager first (set by CharSelector_UI), then the spawn manager,
    // then the spawned player itself.
    public static CharacterInfo GetCurrentCharacter()
    {
        if (Player_Manager.Instance != null)
        {
            CharacterInfo info = Player_Manager.Instance.GetCharacterData();
            if (info != null) return info;
        }

        if (PlayerSpawn_Manager.Instance != null)
        {
            CharacterInfo info = PlayerSpawn_Manager.Instance.GetCharacter();
            if (info != null) return info;
        }

        PlayerControl player = FindPlayer();
        return player != null ? player.CurrentCharacterInfo : null;
    }

    // Name of the current character ("Lune" / "Solis"), or empty if unknown.
    public static string GetCurrentCharacterName()
    {
        CharacterInfo info = GetCurrentCharacter();

        return info != null && info.data != null ? info.data.characterName : string.Empty;
    }

    public static bool IsCharacter(string characterName, string expected)
    {
        return !string.IsNullOrEmpty(characterName) &&
               string.Equals(characterName.Trim(), expected, StringComparison.OrdinalIgnoreCase);
    }

    // Humanoid rigs: the Head bone. Otherwise the first child whose name contains
    // `boneName`. Last resort: the player root.
    public static Transform GetHead(PlayerControl player, string boneName = "Head")
    {
        if (player == null) return null;

        Animator anim = player.Anim;

        if (anim != null && anim.isHuman)
        {
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null) return head;
        }

        if (!string.IsNullOrEmpty(boneName))
        {
            foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf(boneName, StringComparison.OrdinalIgnoreCase) >= 0) return t;
            }
        }

        return player.transform;
    }

    public static bool HasParameter(Animator anim, string name, AnimatorControllerParameterType type)
    {
        if (anim == null || string.IsNullOrEmpty(name) || anim.runtimeAnimatorController == null) return false;

        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            if (p.type == type && p.name == name) return true;
        }

        return false;
    }

    // =========================
    // CAMERA
    // =========================

    // Runtime copy so we never modify a ScriptableObject/prefab request,
    // and so we can set runtime targets (the player is spawned at runtime).
    // The copy is held until released and never touches player control:
    // the GameMode already locks the player, and CameraDirector would
    // otherwise unlock it on release in the middle of a cinematic.
    public static CameraRequest CopyForCinematic(CameraRequest src)
    {
        if (src == null) return null;

        CameraRequest r = new()
        {
            camera = src.camera,
            cameraID = src.cameraID,
            duration = src.duration,
            holdUntilReleased = true,
            activePriority = src.activePriority,
            inactivePriority = src.inactivePriority,
            followTarget = src.followTarget,
            lookAtTarget = src.lookAtTarget,
            followPlayer = src.followPlayer,
            lookAtPlayer = src.lookAtPlayer,
            overrideBlendIn = src.overrideBlendIn,
            blendIn = src.blendIn,
            overrideBlendOut = src.overrideBlendOut,
            blendOut = src.blendOut,
            restoreGameplayCamera = src.restoreGameplayCamera,
            interruptCurrent = true,
            pausePlayer = false,
            mutePlayerAudio = false
        };

        // List elements added in the Inspector can come with 0/0 priorities.
        if (r.activePriority <= r.inactivePriority)
        {
            r.activePriority = 100;
            r.inactivePriority = -100;
        }

        return r;
    }

    public static float BlendInTime(CameraRequest r)
    {
        if (r == null || !r.overrideBlendIn) return 0f;
        if (r.blendIn.Style == Unity.Cinemachine.CinemachineBlendDefinition.Styles.Cut) return 0f;

        return r.blendIn.Time;
    }

    public static void PlayCamera(CameraRequest r)
    {
        if (r == null) return;

        if (CameraEventRelay.Instance != null) CameraEventRelay.Instance.Play(r);
        else if (CameraEventSystem.Instance != null) CameraEventSystem.Instance.Play(r);
        else Debug.LogWarning("[CinematicUtils] No CameraEventRelay/CameraEventSystem in the scene.");
    }

    public static void ReleaseCamera(CameraRequest r)
    {
        if (r == null) return;

        if (CameraEventRelay.Instance != null) CameraEventRelay.Instance.Release(r);
        else if (CameraEventSystem.Instance != null) CameraEventSystem.Instance.Release(r);
    }
}