using System;
using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Attached to the same GameObject as the golfer's <see cref="Animator"/>
    /// to receive keyframe <see cref="AnimationEvent"/> callbacks.
    /// </summary>
    public class GolferAnimationEvents : MonoBehaviour
    {
        public event Action ThrowReleaseReached;

        /// <summary>
        /// Invoked by the <c>OnThrowRelease</c> <see cref="AnimationEvent"/> on the RHBH throw
        /// and putt clips at the release keyframe (while the follow-through animation continues).
        /// </summary>
        public void OnThrowRelease()
        {
            ThrowReleaseReached?.Invoke();
        }
    }
}
