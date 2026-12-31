using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// On every piece of mirror glass that comes with a model (put there when the model is taken in: Editor/TogetherCatalogue). It tells the
    /// mirrors when it comes, so that nobody ever has to go through everything there is in the world to find them.
    /// </summary>
    public sealed class MirrorGlass : MonoBehaviour
    {
        void OnEnable() { Mirrors.Came(this); }
    }
}
