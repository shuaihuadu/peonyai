// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

/// <summary>
/// 包装底层 <see cref="IChatClient"/> 并在释放时同步释放关联的所有者资源（如 SDK 客户端）。
/// </summary>
/// <param name="innerClient">内部对话客户端。</param>
/// <param name="owners">需要随包装器一起释放的底层 SDK 与 HTTP 客户端。</param>
internal sealed class OwnedChatClient(IChatClient innerClient, params IDisposable[] owners) : DelegatingChatClient(innerClient)
{
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (IDisposable owner in owners) { owner.Dispose(); }
        }

        base.Dispose(disposing);
    }
}
