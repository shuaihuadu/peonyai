import { CheckCircle2, Circle, CircleDot, ListTodo, X } from "lucide-react";
import type { ReactElement } from "react";
import type { RunTodoItem } from "./task-conversation";

interface ConversationTodosProps {
    items: readonly RunTodoItem[];
    title: string;
    clearLabel: string;
    statusLabels: Record<RunTodoItem["status"], string>;
    onClear: () => void;
}

export function ConversationTodos({ items, title, clearLabel, statusLabels, onClear }: ConversationTodosProps): ReactElement {
    const completed = items.filter((item) => item.status === "completed").length;
    return <section className="conversation-todos" aria-label={title}>
        <details>
            <summary><ListTodo size={16} aria-hidden="true" />{title}<span>{completed}/{items.length}</span></summary>
            <ul>{items.map((item, index) => {
                const Icon = item.status === "completed" ? CheckCircle2 : item.status === "in_progress" ? CircleDot : Circle;
                return <li key={index} data-todo-status={item.status}>
                    <Icon size={15} aria-hidden="true" /><span className="sr-only">{statusLabels[item.status]}:</span><span>{item.content}</span>
                </li>;
            })}</ul>
        </details>
        <button className="icon-btn" type="button" title={clearLabel} aria-label={clearLabel} onClick={onClear}><X size={15} aria-hidden="true" /></button>
    </section>;
}
