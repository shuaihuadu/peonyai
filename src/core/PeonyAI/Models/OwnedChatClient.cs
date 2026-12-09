// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI.Models;

/// <summary>
/// 包装底层 <see cref="IChatClient"/> 并在释放时同步释放关联的所有者资源（如 SDK 客户端）。
/// </summary>
/// <param name="innerClient">内部对话客户端。</param>
/// <param name="owner">需随客户端一并释放的资源所有者。</param>
internal sealed class OwnedChatClient(IChatClient innerClient, IDisposable owner) : DelegatingChatClient(innerClient)
{
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            owner.Dispose();
        }

        base.Dispose(disposing);
    }
}
