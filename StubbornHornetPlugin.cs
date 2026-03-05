using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GlobalEnums;
using MonoDetour;
using MonoDetour.DetourTypes;
using MonoDetour.HookGen;
[assembly: MonoDetourTargets(typeof(HeroController), GenerateControlFlowVariants = true)]
namespace StubbornHornet;

// TODO - adjust the plugin guid as needed
[BepInAutoPlugin(id: "io.github.MCXGK3.stubbornhornet")]

public partial class StubbornHornetPlugin : BaseUnityPlugin
{
    internal static ManualLogSource logger { get; private set; } = null!;
    internal static StubbornHornetPlugin instance { get; private set; } = null!;
    ConfigEntry<bool> enable = null;
    private void Awake()
    {
        // Put your initialization logic here
        Logger.LogInfo($"Plugin {Name} ({Id}) has loaded!");
        logger = this.Logger;
        instance = this;
        enable = Config.Bind("General", "Enable Mod", true, "Enable or disable the mod.");
    }
    private void Start()
    {
        Md.HeroController.Start.Postfix(AddArrowGame);
        Md.HeroController.Attack.ControlFlowPrefix(ControlAttack);

    }

    private ReturnFlow ControlAttack(HeroController self, ref AttackDirection attackDir)
    {
        try
        {
            if (!enable.Value)
            {
                return ReturnFlow.None;
            }
            var arrowGame = HeroController.instance.GetComponent<ArrowGame>();
            if (arrowGame == null)
            {
                return ReturnFlow.None;
            }
            else
            {
                ArrowDirection expected = arrowGame.CurrentTargetArrow;
                string actualDir = attackDir.ToString();
                if (attackDir == AttackDirection.normal)
                {
                    actualDir = HeroController.instance.cState.facingRight ? "Right" : "Left";
                }

                bool isSuccess = arrowGame.IsAttackAllowed(attackDir);

                if (isSuccess)
                {
                    arrowGame.OnSuccessfulAction();
                    logger.LogDebug($"[Attack] Expected: {expected}, Actual: {actualDir}, Result: SUCCESS");
                    return ReturnFlow.None; // Allow the original method to run
                }
                else
                {
                    arrowGame.TriggerErrorEffect();
                    logger.LogDebug($"[Attack] Expected: {expected}, Actual: {actualDir}, Result: FAILED");
                    return ReturnFlow.SkipOriginal;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError($"An error occurred in {nameof(ControlAttack)}: {ex}");
        }
        return ReturnFlow.None;
    }


    private void AddArrowGame(HeroController self)
    {
        try
        {
            var arrowGame = self.gameObject.AddComponent<ArrowGame>();
            arrowGame.SetModEnabled(true);
        }
        catch (Exception ex)
        {
            logger.LogError($"An error occurred in {nameof(AddArrowGame)}: {ex}");
        }
    }

}
