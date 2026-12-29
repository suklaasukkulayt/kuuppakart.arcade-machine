using UnityEngine;

namespace EuroCity
{
    internal sealed class PedestrianAnimation
    {
        readonly Animator animator;
        readonly CityCrowd crowd;
        readonly bool dedicated;
        readonly string walk;
        readonly float naturalSpeed;
        readonly float idleRate;
        string idle;
        string current;

        internal float Speed { get; }

        // Distances in metres at 30 fps, for playback at 1x.
        internal static float ForwardSpeed(string controller)
        {
            switch (controller)
            {
                case "blind_man":
                case "blind_woman": return 0.77f * 30 / 40;
                case "cane_man": return 0.72f * 30 / 110;
                case "crutches_man":
                case "crutches_woman": return 2.2f * 30 / 96;
                case "prostheticLeg_girl": return 2.73f * 30 / 72;
                case "wheelchair_man":
                case "wheelchair_teen": return 1.7f;
                default: return 0;
            }
        }

        internal PedestrianAnimation(Animator animator, CityCrowd crowd, float forwardSpeed, bool staff)
        {
            this.animator = animator;
            this.crowd = crowd;
            dedicated = forwardSpeed > 0;
            idleRate = crowd.Range(0.88f, 1.1f);

            float roll = crowd.Range(0, 1);
            if (dedicated)
            {
                walk = "forward";
                naturalSpeed = forwardSpeed;
            }
            else if (staff || roll < 0.26f)
            {
                walk = "Slow";
                naturalSpeed = 0.77f * 30 / 40;
            }
            else if (roll < 0.34f)
            {
                walk = "PhoneWalk";
                naturalSpeed = 0.77f * 30 / 40;
            }
            else if (roll < 0.37f)
            {
                walk = "Jog";
                naturalSpeed = 2.54f;
            }
            else if (roll < 0.38f)
            {
                walk = "Run";
                naturalSpeed = 3.19f * 30 / 20;
            }
            else
            {
                walk = "Walk";
                naturalSpeed = 0.853f * 30 / 15;
            }

            Speed = naturalSpeed * crowd.Range(0.88f, 1.12f);
            ChooseIdle();
        }

        internal void ChooseIdle()
        {
            if (dedicated) idle = "idle";
            else if (walk == "PhoneWalk") idle = "PhoneIdle";
            else if (crowd.Chance(0.14f)) idle = "SelfCheck";
            else idle = crowd.Chance(0.5f) ? "IdleA" : "IdleB";
        }

        internal void Begin(bool moving)
        {
            current = moving ? walk : idle;
            animator.Play("Base Layer." + current, 0, crowd.Range(0, 1));
            animator.speed = moving ? Speed / naturalSpeed : idleRate;
        }

        internal void Tick(float speed)
        {
            // Actual travel already includes speed variation, braking and avoidance.
            float rate = speed / naturalSpeed;
            bool moving = rate > (current == walk ? 0.08f : 0.16f);
            string state = moving ? walk : idle;
            if (current != state)
            {
                current = state;
                animator.CrossFadeInFixedTime("Base Layer." + state, 0.22f, 0);
            }
            animator.speed = moving ? rate : idleRate;
        }
    }
}
