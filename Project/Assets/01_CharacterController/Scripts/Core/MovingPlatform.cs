// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.CharacterController
{
    /// <summary>
    ///     A platform moved by script on a fixed clock: back and forth between two points and/or spinning. It keeps its
    ///     pose before and after the last step, so a passenger can be carried by exactly the same motion
    /// </summary>
    public class MovingPlatform : MonoBehaviour
    {
        public Vector3 From, To;
        /// <summary> Seconds for a full trip there and back; 0 keeps it still </summary>
        public float Period = 6f;
        /// <summary> Degrees per second about +y </summary>
        public float Spin;
        public float Time { get; private set; }

        Matrix4x4 previous, current;
        Quaternion baseRotation;

        public float YawDelta { get; private set; }

        public void Init(Vector3 from, Vector3 to, float period, float spin)
        {
            From = from;
            To = to;
            Period = period;
            Spin = spin;
            baseRotation = transform.rotation;
            Time = 0f;
            Apply();
            previous = current;
        }

        Vector3 PositionAt(float t)
        {
            if (Period <= 0f) return From;
            // Eased ping-pong, so it pauses gently at each end
            float phase = Mathf.Repeat(t / Period, 1f);
            float s = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            return Vector3.Lerp(From, To, s);
        }

        void Apply()
        {
            transform.SetPositionAndRotation(PositionAt(Time), Quaternion.Euler(0f, Spin * Time, 0f) * baseRotation);
            current = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        }

        public void Advance(float dt)
        {
            previous = current;
            Time += dt;
            Apply();
            YawDelta = Spin * dt;
        }

        /// <summary> Where a point that was riding the platform before the last step is now </summary>
        public Vector3 Carry(Vector3 point) => current.MultiplyPoint3x4(previous.inverse.MultiplyPoint3x4(point));
    }
}
