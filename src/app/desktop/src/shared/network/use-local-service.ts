import { useMutation, useQuery } from "@tanstack/react-query";
import type { HostLifecycle } from "../../global";
import { hostClient } from "./host-client";

const serviceQueryKey = ["local-service"] as const;

type ServiceState = "checking" | "starting" | "online" | "failed" | "offline" | "browser";
type ServiceIssue = Extract<HostLifecycle, { issue: string }>["issue"] | "unreachable";

interface ServiceStatus {
    state: ServiceState;
    issue?: ServiceIssue;
    canRestart?: boolean;
}

async function checkLocalService(signal: AbortSignal): Promise<ServiceStatus> {
    const bridge = window.peonyai;
    if (!bridge?.getHostConnection) return { state: "browser" };

    let lifecycle: HostLifecycle | undefined;
    try {
        lifecycle = await bridge.getHostLifecycle?.();
        if (lifecycle?.state === "starting") return { state: "starting" };
        if (lifecycle?.state === "failed" || lifecycle?.state === "offline") {
            return { ...lifecycle, canRestart: true };
        }
        await hostClient.health(AbortSignal.any([signal, AbortSignal.timeout(3_000)]));
        return { state: "online" };
    } catch {
        return { state: "offline", issue: "unreachable", canRestart: lifecycle?.state === "ready" };
    }
}

export function useLocalService() {
    const query = useQuery({
        queryKey: serviceQueryKey,
        queryFn: ({ signal }) => checkLocalService(signal),
        refetchInterval: (current) => {
            const state = current.state.data?.state;
            return state === "browser" ? false : state === "starting" ? 1_000 : 5_000;
        },
        retry: false,
    });
    const check = () => query.refetch({ cancelRefetch: false });
    const manualCheck = useMutation({ mutationFn: check });
    const retry = useMutation({
        mutationFn: async () => {
            const current = await check();
            if (current.data?.canRestart) {
                await window.peonyai?.retryHost?.();
                await check();
            }
        },
    });

    const status: ServiceStatus = query.data ?? { state: "checking" };
    return {
        ...status,
        checking: manualCheck.isPending,
        retrying: retry.isPending,
        check: manualCheck.mutate,
        retry: retry.mutate,
    };
}

export type LocalService = ReturnType<typeof useLocalService>;
