using UnityEngine;

namespace ToxicDepths
{
    internal interface IConversation
    {
        bool Show(Camera camera, PlayerMovement listener);
        void Close();
    }
}
