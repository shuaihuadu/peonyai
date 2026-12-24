// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed class PeonyRunTodoTool(Action<AgentRunEvent> emitEvent)
{
    public AIFunction Create() => AIFunctionFactory.Create(this.Update, "update_run_todos",
        "Update the user-visible progress for a multi-step task. Send the full list and update it as work progresses. This does not execute any task.");

    private string Update(RunTodoItem[]? items)
    {
        if (items is null || items.Length > 50 || items.Any(static item => item is null ||
            string.IsNullOrWhiteSpace(item.Content) || item.Content.Length > 500 ||
            item.Status is not ("pending" or "in_progress" or "completed")))
        {
            return "Provide up to 50 non-empty items, up to 500 characters each, with status pending, in_progress, or completed.";
        }

        emitEvent(new RunTodoUpdatedEvent(items));
        return "Updated the current run's todos.";
    }
}
