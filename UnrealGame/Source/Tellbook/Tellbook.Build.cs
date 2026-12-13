using UnrealBuildTool;
public class Tellbook : ModuleRules {
    public Tellbook(ReadOnlyTargetRules target) : base(target) {
        PCHUsage=PCHUsageMode.UseExplicitOrSharedPCHs;
        PublicDependencyModuleNames.AddRange(new[]{"Core","CoreUObject","Engine","InputCore","UMG","Slate","SlateCore","Json"});
        foreach (string file in new[] {"GoogleSans-Regular.ttf", "GoogleSans-Bold.ttf", "OFL.txt"})
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(target.ProjectFile.Directory.FullName, "Content", "Type", file)))
                RuntimeDependencies.Add("$(ProjectDir)/Content/Type/" + file, StagedFileType.NonUFS);
        }
        RuntimeDependencies.Add("$(ProjectDir)/Binaries/Win64/Tellbook.Intelligence.exe", StagedFileType.NonUFS);
    }
}
