using System;
using UnityEngine;

namespace Game
{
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
        public Sprite[] front = new Sprite[3];
        public Sprite[] back = new Sprite[3];
        public Sprite[] left = new Sprite[3];
        public Sprite[] right = new Sprite[3];

        public Sprite GetFrame(BombermanFacingDirection direction, int frameIndex)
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

            frameIndex = Mathf.Clamp(frameIndex,0,frames.Length - 1);

            if (frames[frameIndex] != null)
                return frames[frameIndex];

            foreach (Sprite frame in frames)
            {
                if (frame != null)
                    return frame;
            }

            return null;
        }
    }
}