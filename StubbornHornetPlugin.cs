using BepInEx;

namespace StubbornHornet;

// TODO - adjust the plugin guid as needed
[BepInAutoPlugin(id: "io.github.MCXGK3.stubbornhornet")]
public partial class StubbornHornetPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        // Put your initialization logic here
        Logger.LogInfo($"Plugin {Name} ({Id}) has loaded!");
    }
}
