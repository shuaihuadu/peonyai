import { afterEach, expect, it, vi } from "vitest";
import { useAppStore } from "./app-store";

afterEach(() => {
    const { notices, removeNotice } = useAppStore.getState();
    for (const notice of notices) removeNotice(notice.id);
    vi.useRealTimers();
});

it("updates notices in place, resetting their expiry and keeping persistent notices", () => {
    vi.useFakeTimers();
    const { showNotice, removeNotice } = useAppStore.getState();
    showNotice({ id: "timed", message: "First", durationMs: 200 });
    showNotice({ id: "persistent", message: "Keep visible", dismissible: true });
    vi.advanceTimersByTime(150);
    showNotice({ id: "timed", message: "Updated", durationMs: 200 });

    vi.advanceTimersByTime(100);
    expect(useAppStore.getState().notices.map((notice) => notice.message)).toEqual(["Updated", "Keep visible"]);
    vi.advanceTimersByTime(100);
    expect(useAppStore.getState().notices.map((notice) => notice.id)).toEqual(["persistent"]);

    removeNotice("persistent");
    expect(useAppStore.getState().notices).toEqual([]);
});
