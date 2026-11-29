
using System;
using UnityEngine;

public enum BombermanFacingDirection
{
    Front,
    Back,
    Left,
    Right
}

[Serializable]
public class BombermanPlayerAnimationSet
{
    [Header("Front Animation")]
    public Sprite[] front = new Sprite[3];

    [Header("Back Animation")]
    public Sprite[] back = new Sprite[3];

    [Header("Left Animation")]
    public Sprite[] left = new Sprite[3];

    [Header("Right Animation")]
    public Sprite[] right = new Sprite[3];

    public Sprite GetFrame(
        BombermanFacingDirection direction,
        int frameIndex)
    {
        Sprite[] frames = null;

        switch (direction)
        {
            case BombermanFacingDirection.Front:
                frames = front;
                break;

            case BombermanFacingDirection.Back:
                frames = back;
                break;

            case BombermanFacingDirection.Left:
                frames = left;
                break;

            case BombermanFacingDirection.Right:
                frames = right;
                break;
        }

        if (frames == null || frames.Length == 0)
            return null;

        frameIndex = Mathf.Clamp(
            frameIndex,
            0,
            frames.Length - 1
        );

        if (frames[frameIndex] != null)
            return frames[frameIndex];

        // Fallback if a particular frame hasn't been assigned.
        foreach (Sprite frame in frames)
        {
            if (frame != null)
                return frame;
        }

        return null;
    }
}
