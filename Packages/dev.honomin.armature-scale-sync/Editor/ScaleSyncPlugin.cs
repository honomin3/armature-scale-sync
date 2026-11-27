// MIT License. Copyright (c) 2026 Armature Scale Sync contributors.
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using Honomin.ArmatureScaleSync.Editor;

[assembly: ExportsPlugin(typeof(ScaleSyncPlugin))]
namespace Honomin.ArmatureScaleSync.Editor
{
    [RunsOnAllPlatforms]
    public sealed class ScaleSyncPlugin : Plugin<ScaleSyncPlugin>
    {
        public override string QualifiedName => "dev.honomin.armature-scale-sync";
        public override string DisplayName => "Armature Scale Sync";
        protected override void Configure()
        {
            var preview = new ScalePreviewFilter();
            InPhase(BuildPhase.FirstChance).Run("Register owned preview input assets", PreviewInputRegistration.Register);
            InPhase(BuildPhase.Resolving).BeforePlugin("nadena.dev.modular-avatar")
                .Run("Capture scale declarations and binding identities", BuildScaleApplier.Prepare)
                .PreviewingWith(new ScalePreviewFilter.RestoreFilter(preview));
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("nadena.dev.modular-avatar")
                .BeforePlugin("nadena.dev.modular-avatar.late-transform-stages")
                .WithRequiredExtension(typeof(AnimatorServicesContext), sequence =>
                {
                    sequence.Run("Apply hierarchical scale and rebase virtual curves", BuildScaleApplier.Apply)
                        .PreviewingWith(preview);
                });
        }
    }
}
