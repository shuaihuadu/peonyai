import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  hostClient,
  type ModelAuthenticationMethod,
  type ModelProviderType,
} from "./host-client";

describe("model provider request serialization", () => {
  const fetchMock = vi.fn(async () => new Response("{}", { status: 200 }));

  beforeEach(() => {
    fetchMock.mockClear();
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
    vi.unstubAllGlobals();
  });

  it.each<[ModelProviderType, ModelAuthenticationMethod]>([
    ["OpenAIChatCompletion", "ApiKey"],
    ["ClaudeMessages", "ApiKey"],
    ["OpenAICompatible", "ApiKey"],
    ["AzureOpenAI", "ApiKey"],
    ["AzureOpenAI", "AzureCli"],
    ["AzureOpenAI", "ClientSecret"],
  ])("encodes %s with %s as string HTTP enums", async (providerType, authenticationMethod) => {
    await hostClient.saveModelProvider({
      id: "",
      name: "Test provider",
      type: providerType,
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
    const request = (fetchMock.mock.calls as unknown as [string, RequestInit][])[0][1];
    expect(JSON.parse(request.body as string)).toMatchObject({
      type: providerType,
      authenticationMethod,
      name: "Test provider",
      defaultModel: "deployment",
    });
  });

  it("preserves numeric enums when updating an existing provider", async () => {
    await hostClient.saveModelProvider({
      id: "existing-provider",
      name: "Existing provider",
      type: 3,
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
    const request = (fetchMock.mock.calls as unknown as [string, RequestInit][])[0][1];
    expect(JSON.parse(request.body as string)).toMatchObject({
      type: 3,
      authenticationMethod: 2,
      tenantId: "11111111-1111-1111-1111-111111111111",
      clientId: "22222222-2222-2222-2222-222222222222",
    });
  });
});