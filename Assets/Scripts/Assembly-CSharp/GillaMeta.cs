// The Meta Quest Platform SDK (Oculus.Platform) was removed with the rest of the Quest
// integration. This build never talks to Meta's servers: player names fall back to
// "GILLA + four digits" (see GillaName), and purchases run on coins (GillaPurchases).
// The class is kept so anything that still references the type keeps compiling.
using UnityEngine;

public class GillaMeta : MonoBehaviour
{
    public const string AppId = "";

    [RuntimeInitializeOnLoadMethod(0)]
    private static void Boot()
    {
        // No Meta Platform SDK to initialise.
    }
}
