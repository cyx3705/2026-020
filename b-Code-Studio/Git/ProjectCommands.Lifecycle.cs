using System.Security.Cryptography;
using HistoryVulcan.Core.Commands;

namespace HistoryJanus.Git;

public static partial class ProjectCommands
{
    private static CommandDescriptor BuildRefresh(ProjectService projects) => new()
    {
        Name = "janus.proj.refresh",
        CommandClass = "proj",
        Summary = "查询各项目远端并刷新生命周期状态",
        Example = "janus.proj.refresh",
        Handler = async ctx =>
        {
            var rows = await projects.RefreshProjectsAsync(ctx.Cancellation);
            return CommandResult.Ok($"已刷新 {rows.Count} 个项目的远端状态", rows);
        },
    };

    private static CommandDescriptor BuildSync(ProjectService projects, HistoryRecorder history) => new()
    {
        Name = "janus.proj.sync",
        CommandClass = "proj",
        Summary = "同步项目分支，分叉时检查后尝试合并",
        Example = "janus.proj.sync name=2026-018-MyAPI",
        Parameters = [ProjectNameParameter()],
        Handler = async ctx =>
        {
            var name = ctx.RequireString("name");
            var result = await projects.SyncAsync(name, ctx.Cancellation, ctx.Progress);
            history.Record(name, "sync", result.Snapshot?.Message ?? result.Message,
                result.Success ? "成功" : "失败");
            return result.Success
                ? CommandResult.Ok(result.Message, result.Snapshot)
                : CommandResult.Fail(result.Message);
        },
    };

    private static CommandDescriptor BuildArchive(ProjectService projects, HistoryRecorder history) => new()
    {
        Name = "janus.proj.archive",
        CommandClass = "proj",
        Summary = "复核远端一致后只保留直属 z/Z 文件夹并移除本地工作树",
        Example = "janus.proj.archive name=2026-018-MyAPI",
        Parameters = [ProjectNameParameter(), ConfirmationRequestParameter],
        Level = CommandLevel.Ask,
        Annotations = new Dictionary<string, string> { ["maskedInputParameters"] = ConfirmationRequestParameter.Name },
        ConfirmPrompt = ctx =>
        {
            var name = ctx.RequireString("name").Trim();
            if (projects.IsProtected(name)) return null;
            var prompt = $"确定归档项目 {name} 吗？\n\n将重新 fetch 并验证本地/远端一致，随后只保留项目根下直属 z/Z 文件夹。";
            var request = ctx.GetString(ConfirmationRequestParameter.Name);
            if (request is not { Length: 64 } || !request.All(char.IsAsciiHexDigit)) return prompt;
            // The digest can cross the confirmation callback without logging the request value.
            var digest = Convert.ToHexString(SHA256.HashData(Convert.FromHexString(request)));
            return $"{prompt}\n[confirmationrequest={digest}]";
        },
        Handler = async ctx =>
        {
            var name = ctx.RequireString("name");
            var result = await projects.ArchiveAsync(name, ctx.Cancellation);
            history.Record(name, "archive", result.Message, result.Success ? "成功" : "失败");
            return result.Success ? CommandResult.Ok(result.Message) : CommandResult.Fail(result.Message);
        },
    };

    private static CommandDescriptor BuildPull(ProjectService projects, HistoryRecorder history) => new()
    {
        Name = "janus.proj.pull",
        CommandClass = "proj",
        Summary = "分段取回远端并优先恢复本地 z 资产",
        Example = "janus.proj.pull name=2026-018-MyAPI",
        Parameters = [ProjectNameParameter()],
        Handler = async ctx =>
        {
            var name = ctx.RequireString("name");
            var result = await projects.PullAsync(name, ctx.Progress, ctx.Cancellation);
            history.Record(name, "pull", result.Message, result.Success ? "成功" : "失败");
            return result.Success ? CommandResult.Ok(result.Message) : CommandResult.Fail(result.Message);
        },
    };

    internal static ParameterSpec ConfirmationRequestParameter { get; } = new()
    {
        Name = "confirmationrequest",
        Description = "客户端自动绑定确认会话时填写的请求值，省略时沿用宿主确认",
    };

    private static ParameterSpec ProjectNameParameter() => new()
    {
        Name = "name",
        Description = "已登记项目名（目录名）",
        Required = true,
        Position = 0,
    };
}
