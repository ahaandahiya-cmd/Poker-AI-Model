using UnrealBuildTool;
public class TellbookEditorTarget : TargetRules {
    public TellbookEditorTarget(TargetInfo target) : base(target) { Type=TargetType.Editor; DefaultBuildSettings=BuildSettingsVersion.Latest; ExtraModuleNames.Add("Tellbook"); }
}
