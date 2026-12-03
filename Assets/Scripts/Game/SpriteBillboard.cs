using UnityEngine;

namespace Game
{
    public class SpriteBillboard : MonoBehaviour
    {
        private Camera _targetCamera;

        private void LateUpdate()
        {
            if (_targetCamera == null)
                _targetCamera = Camera.main;

            if (_targetCamera == null)
                return;

            Vector3 direction = _targetCamera.transform.position - transform.position;

            if (direction.sqrMagnitude < 0.0001f)
                return;

            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}