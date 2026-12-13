using UnrealBuildTool;
public class TellbookTarget : TargetRules {
    public TellbookTarget(TargetInfo target) : base(target) { Type=TargetType.Game; DefaultBuildSettings=BuildSettingsVersion.Latest; ExtraModuleNames.Add("Tellbook"); }
}
