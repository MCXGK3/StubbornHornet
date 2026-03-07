using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GlobalEnums;
using MonoDetour;
using MonoDetour.DetourTypes;
using MonoDetour.HookGen;
using Silksong.FsmUtil;
[assembly: MonoDetourTargets(typeof(HeroController), GenerateControlFlowVariants = true)]
[assembly: MonoDetourTargets(typeof(PlayMakerFSM), GenerateControlFlowVariants = true)]
namespace StubbornHornet;

// TODO - adjust the plugin guid as needed
[BepInAutoPlugin(id: "io.github.MCXGK3.stubbornhornet")]
[BepInDependency("org.silksong-modding.fsmutil")]
[BepInDependency(PrepatcherPlugin.PrepatcherPlugin.Id)]
public partial class StubbornHornetPlugin : BaseUnityPlugin
{
    internal static ManualLogSource logger { get; private set; } = null!;
    internal static StubbornHornetPlugin instance { get; private set; } = null!;
    ConfigEntry<bool> enable = null;
    ConfigEntry<int> arrowCount = null;
    ConfigEntry<float> arrowOpacity = null;
    ConfigEntry<float> soundVolume = null;
    private void Awake()
    {
        // Put your initialization logic here
        Logger.LogInfo($"Plugin {Name} ({Id}) has loaded!");
        logger = this.Logger;
        instance = this;
        enable = Config.Bind("General", "Enable Mod", true, "Enable or disable the mod.");
        arrowCount = Config.Bind("General", "Arrow Count", 4, "Number of arrows.");
        arrowOpacity = Config.Bind("General", "Arrow Opacity", 1f, "Opacity of the arrows.");
        soundVolume = Config.Bind("General", "Sound Volume", 5f, "Volume of the sound effects.");
        arrowCount.SettingChanged += (s, e) =>
        {
            ApplyArrowSettings();
        };
        arrowOpacity.SettingChanged += (s, e) =>
        {
            ApplyArrowSettings();
        };
        soundVolume.SettingChanged += (s, e) =>
        {
            ApplyArrowSettings();
        };
    }
    private void Start()
    {
        Md.HeroController.Start.Postfix(AddArrowGame);
        Md.HeroController.Attack.ControlFlowPrefix(ControlAttack);
        Md.HeroController.CanNailArt.Postfix(PostfixCanNailArt);
        Md.PlayMakerFSM.Start.Prefix(PlayMakerFSMStartPrefix);
        Md.HeroController.GetWillThrowTool.Postfix(ControlGetWillThrowTool);
    }

    private void ApplyArrowSettings()
    {
        if (HeroController.instance != null)
        {
            var arrowGame = HeroController.instance.GetComponent<ArrowGame>();
            arrowGame.UpdateConfig(instance.arrowCount.Value + 1, instance.arrowOpacity.Value, instance.soundVolume.Value);
        }
    }



    private void PlayMakerFSMStartPrefix(PlayMakerFSM self)
    {
        try
        {
            if (self.FsmName == "Sprint" && self.gameObject.name.Contains("Hornet"))
            {
                self.AddTransition("Dash Stab Dir", "CANCEL", "Regain Control Normal");
                self.InsertMethod("Dash Stab Dir", 0, (action) =>
                {
                    if (!instance.enable.Value)
                        return;
                    var arrowGame = HeroController.instance.GetComponent<ArrowGame>();
                    if (arrowGame == null)
                        return;
                    ArrowDirection targetDir = arrowGame.CurrentTargetArrow;
                    bool facingRight = HeroController.instance.cState.facingRight;
                    bool isMatch = (targetDir == ArrowDirection.Right && facingRight) ||
                                    (targetDir == ArrowDirection.Left && !facingRight);
                    if (!isMatch)
                    {
                        arrowGame.TriggerErrorEffect();
                        logger.LogDebug($"[NailArt] Expected: {(facingRight ? "Right" : "Left")}, Actual: {targetDir}, Result: FAILED");
                        action.fsmComponent.SendEvent("CANCEL");
                    }
                    else
                    {
                        arrowGame.OnSuccessfulAction();
                        logger.LogDebug($"[NailArt] Expected: {(facingRight ? "Right" : "Left")}, Actual: {targetDir}, Result: SUCCESS");
                    }
                }
                );
            }
            else if (self.FsmName == "Harpoon Dash" && self.gameObject.name.Contains("Hornet"))
            {
                self.AddTransition("Kick Up?", "CANCEL", "Regain Control");
                self.InsertMethod("Kick Up?", 0, (action) =>
                {
                    if (!instance.enable.Value)
                        return;
                    var arrowGame = HeroController.instance.GetComponent<ArrowGame>();
                    if (arrowGame == null)
                        return;
                    ArrowDirection targetDir = arrowGame.CurrentTargetArrow;
                    bool facingRight = HeroController.instance.cState.facingRight;
                    bool isMatch = (targetDir == ArrowDirection.Right && facingRight) ||
                                    (targetDir == ArrowDirection.Left && !facingRight);
                    if (!isMatch)
                    {
                        arrowGame.TriggerErrorEffect();
                        logger.LogDebug($"[NailArt] Expected: {(facingRight ? "Right" : "Left")}, Actual: {targetDir}, Result: FAILED");
                        action.fsmComponent.SendEvent("CANCEL");
                        HeroController.instance.StartAnimationControlToIdle();
                    }
                    else
                    {
                        arrowGame.OnSuccessfulAction();
                        logger.LogDebug($"[NailArt] Expected: {(facingRight ? "Right" : "Left")}, Actual: {targetDir}, Result: SUCCESS");
                    }
                }
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError($"An error occurred in {nameof(PlayMakerFSMStartPrefix)}: {ex}");
        }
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
            ApplyArrowSettings();

        }
        catch (Exception ex)
        {
            logger.LogError($"An error occurred in {nameof(AddArrowGame)}: {ex}");
        }
    }

    private static void PostfixCanNailArt(HeroController self, ref bool __result)
    {
        try
        {
            if (!instance.enable.Value)
                return;

            var arrowGame = HeroController.instance.GetComponent<ArrowGame>();
            if (arrowGame == null)
                return;

            if (__result)
            {
                ArrowDirection targetDir = arrowGame.CurrentTargetArrow;
                bool facingRight = HeroController.instance.cState.facingRight;

                bool isMatch = (targetDir == ArrowDirection.Right && facingRight) ||
                               (targetDir == ArrowDirection.Left && !facingRight);

                if (!isMatch)
                {
                    __result = false;
                    arrowGame.TriggerErrorEffect();
                    logger.LogDebug($"[NailArt] Expected: {(facingRight ? "Right" : "Left")}, Actual: {targetDir}, Result: FAILED");
                }
                else
                {
                    arrowGame.OnSuccessfulAction();
                    logger.LogDebug($"[NailArt] Expected: {(facingRight ? "Right" : "Left")}, Actual: {targetDir}, Result: SUCCESS");
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError($"Error in PostfixCanNailArt: {ex}");
        }
    }

    private void ControlGetWillThrowTool(HeroController self, ref bool reportFailure, ref bool returnValue)
    {
        try
        {
            if (!enable.Value)
            {
                return;
            }

            var arrowGame = HeroController.instance.GetComponent<ArrowGame>();
            if (arrowGame == null)
            {
                return;
            }
            if (!returnValue)
            {
                return;
            }


            bool isHoldingUp = InputHandler.Instance.inputActions.Up.IsPressed;
            bool isHoldingDown = InputHandler.Instance.inputActions.Down.IsPressed;

            ArrowDirection targetDir = arrowGame.CurrentTargetArrow;
            bool facingRight = HeroController.instance.cState.facingRight;

            bool isAllowed = false;

            if (isHoldingUp || isHoldingDown)
            {
                if (isHoldingUp && targetDir == ArrowDirection.Up)
                {
                    isAllowed = true;
                }
                else if (isHoldingDown && targetDir == ArrowDirection.Down)
                {
                    isAllowed = true;
                }
            }
            else
            {
                if ((targetDir == ArrowDirection.Right && facingRight) ||
                    (targetDir == ArrowDirection.Left && !facingRight))
                {
                    isAllowed = true;
                }
            }

            if (isAllowed)
            {
                arrowGame.OnSuccessfulAction();
                logger.LogDebug($"[GetWillThrowTool]  Target: {targetDir}, FacingRight: {facingRight}, Result: SUCCESS");
                return;
            }
            else
            {
                arrowGame.TriggerErrorEffect();
                returnValue = false;
                logger.LogDebug($"[GetWillThrowTool]  Target: {targetDir}, FacingRight: {facingRight}, Result: FAILED");
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogError($"An error occurred in {nameof(ControlGetWillThrowTool)}: {ex}");
        }
        return;
    }

}
