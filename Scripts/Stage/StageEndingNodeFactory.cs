using BaseLib.Utils.NodeFactories;
using Godot;

namespace STS2_Tomorin_Mod.Stage;

/// <summary>通过 BaseLib 将纯资产场景转换成运行时节点，资源导出无需加载 Mod 的 C# 工程。</summary>
internal sealed class StageEndingNodeFactory : NodeFactory<NStageEnding>
{
    public StageEndingNodeFactory() : base([
        new NodeInfo<VideoStreamPlayer>("Aspect/Video"),
        new NodeInfo<TextureRect>("Aspect/LastFrame"),
        new NodeInfo<ColorRect>("Black"),
    ]) { }

    protected override void ConvertScene(NStageEnding target, Node? source)
    {
        if (source != null)
            foreach (var child in source.FindChildren("*", "", true, false)) child.Owner = null;
        base.ConvertScene(target, source);
    }

    protected override void GenerateNode(Node target, INodeInfo required) =>
        throw new InvalidOperationException($"Ending scene is missing required node: {required.Path}");
}
