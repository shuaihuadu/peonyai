import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useAppStore } from "../../stores/app-store";
import {
    hostClient,
    HostRequestError,
    type ModelAuthenticationMethod,
    type ModelApiFormat,
    type ModelEndpointType,
} from "./host-client";

describe("host JSON requests", () => {
    const fetchMock = vi.fn<typeof fetch>();

    beforeEach(() => {
        fetchMock.mockReset();
        fetchMock.mockImplementation(
            async () => new Response("{}", { status: 200 }),
        );
        vi.stubGlobal("window", {
            peonyai: {
                getHostConnection: async () => ({
                    baseUrl: "http://127.0.0.1:57989",
                    token: "test-host-token",
                }),
            },
        });
        vi.stubGlobal("fetch", fetchMock);
    });

    afterEach(() => {
        useAppStore.getState().setLocale("zh-CN");
        vi.unstubAllGlobals();
    });

    it("sends the current UI language on each request", async () => {
        await hostClient.listAgents();
        useAppStore.getState().setLocale("en-US");
        await hostClient.listAgents();

        expect(
            fetchMock.mock.calls.map(([, init]) =>
                new Headers(init?.headers).get("Accept-Language"),
            ),
        ).toEqual(["zh-CN", "en-US"]);
    });

    it("uses the renewed address and token after the local service restarts", async () => {
        const getHostConnection = vi.fn()
            .mockResolvedValueOnce({ baseUrl: "http://127.0.0.1:50001", token: "previous" })
            .mockResolvedValueOnce(null)
            .mockResolvedValueOnce({ baseUrl: "http://127.0.0.1:50002", token: "renewed" });
        vi.stubGlobal("window", { peonyai: { getHostConnection } });

        await hostClient.listAgents();
        await expect(hostClient.listAgents()).rejects.toThrow("Local service is not connected");
        await hostClient.listAgents();

        expect(fetchMock.mock.calls.map(([url, init]) => [url, new Headers(init?.headers).get("X-PeonyAI-Token")])).toEqual([
            ["http://127.0.0.1:50001/api/agents", "previous"],
            ["http://127.0.0.1:50002/api/agents", "renewed"],
        ]);
    });

    it("does not contact any host from a browser without the desktop bridge", async () => {
        vi.stubGlobal("window", {});
        await expect(hostClient.health()).rejects.toThrow("Local service is not connected");
        expect(fetchMock).not.toHaveBeenCalled();
    });

    it.each([
        [
            {
                code: "folder.path_required",
                detail: "请选择目录。",
                title: "缺少目录",
            },
            "请选择目录。",
            "folder.path_required",
        ],
        [
            {
                code: "folder.path_required",
                detail: " ",
                title: "Missing folder",
            },
            "Missing folder",
            "folder.path_required",
        ],
        [{ code: 42, detail: 0, title: null }, "HTTP 400", undefined],
    ])("reads structured error %j", async (problem, message, code) => {
        fetchMock.mockResolvedValueOnce(
            new Response(JSON.stringify(problem), {
                status: 400,
                headers: {
                    "Content-Type": "application/problem+json; charset=utf-8",
                },
            }),
        );

        const request = hostClient.listAgents();
        await expect(request).rejects.toBeInstanceOf(HostRequestError);
        await expect(request).rejects.toMatchObject({
            message,
            status: 400,
            code,
        });
    });

    it.each([
        ["text/plain", "Legacy host failure", "Legacy host failure"],
        ["text/plain", "", "HTTP 404"],
        ["application/problem+json", "{", "HTTP 404"],
    ])(
        "falls back on %s responses without usable problem details",
        async (contentType, body, message) => {
            fetchMock.mockResolvedValueOnce(
                new Response(body, {
                    status: 404,
                    headers: { "Content-Type": contentType },
                }),
            );

            await expect(hostClient.listAgents()).rejects.toMatchObject({
                message,
                status: 404,
            });
        },
    );

    it.each<[ModelApiFormat, ModelEndpointType, ModelAuthenticationMethod]>([
        ["OpenAIChatCompletions", "Custom", "None"],
        ["OpenAIResponses", "OpenAI", "ApiKey"],
        ["AnthropicMessages", "Anthropic", "ApiKey"],
        ["GeminiGenerateContent", "Google", "ApiKey"],
        ["AnthropicMessages", "Azure", "ApiKey"],
        ["OpenAIResponses", "Azure", "AzureCli"],
        ["OpenAIChatCompletions", "Azure", "ClientSecret"],
    ])(
        "encodes %s on %s with %s as string HTTP enums",
        async (apiFormat, endpointType, authenticationMethod) => {
            await hostClient.saveModelProvider({
                id: "",
                name: "Test provider",
                apiFormat,
                endpointType,
                authenticationMethod,
                tenantId: null,
                clientId: null,
                baseUrl: "https://resource.openai.azure.com",
                defaultModel: "deployment",
                enabled: true,
            });

            expect(fetchMock).toHaveBeenCalledWith(
                "http://127.0.0.1:57989/api/models/providers",
                expect.objectContaining({ method: "POST" }),
            );
            const request = (
                fetchMock.mock.calls as unknown as [string, RequestInit][]
            )[0][1];
            expect(JSON.parse(request.body as string)).toMatchObject({
                apiFormat,
                endpointType,
                authenticationMethod,
                name: "Test provider",
                defaultModel: "deployment",
            });
        },
    );

    it("preserves numeric enums when updating an existing provider", async () => {
        await hostClient.saveModelProvider({
            id: "existing-provider",
            name: "Existing provider",
            apiFormat: 1,
            endpointType: 4,
            authenticationMethod: 2,
            tenantId: "11111111-1111-1111-1111-111111111111",
            clientId: "22222222-2222-2222-2222-222222222222",
            baseUrl: "https://resource.openai.azure.com",
            defaultModel: "deployment",
            enabled: true,
        });

        expect(fetchMock).toHaveBeenCalledWith(
            "http://127.0.0.1:57989/api/models/providers/existing-provider",
            expect.objectContaining({ method: "PUT" }),
        );
        const request = (
            fetchMock.mock.calls as unknown as [string, RequestInit][]
        )[0][1];
        expect(JSON.parse(request.body as string)).toMatchObject({
            apiFormat: 1,
            endpointType: 4,
            authenticationMethod: 2,
            tenantId: "11111111-1111-1111-1111-111111111111",
            clientId: "22222222-2222-2222-2222-222222222222",
        });
    });
});
