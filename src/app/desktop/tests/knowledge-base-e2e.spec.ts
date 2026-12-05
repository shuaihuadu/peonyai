import { _electron as electron, expect, test } from "@playwright/test";
import electronPath from "electron";
import { access, readFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import type {
    PeonyAIDesktopApi,
    KnowledgeBase,
    KnowledgeBaseDocument,
} from "../src/shared/network/contracts.js";
import { applicationEntry } from "./fixtures/test-data.js";

const webApiUrl = process.env.PEONYAI_E2E_WEBAPI_URL;
const username = process.env.PEONYAI_E2E_USERNAME ?? "admin";
const password = process.env.PEONYAI_E2E_PASSWORD ?? "admin";

test.skip(
    !webApiUrl,
    "Set PEONYAI_E2E_WEBAPI_URL to run the real knowledge base E2E test.",
);

test("uploads and parses an independent knowledge base document", async ({
    browserName,
}, testInfo) => {
    test.setTimeout(120_000);
    const runId = `${Date.now()}-${process.pid}`;
    const knowledgeBaseName = `E2E Knowledge Base ${runId}`;
    const fileName = `e2e-${runId}.txt`;
    const marker = `peonyai-knowledge-base-e2e-${runId}`;
    const fileContent = `Knowledge base end-to-end verification\n${marker}\n`;
    const application = await electron.launch({
        executablePath: electronPath as unknown as string,
        args: [
            applicationEntry,
            `--user-data-dir=${testInfo.outputPath(`${browserName}-user-data`)}`,
        ],
        env: {
            ...process.env,
            PEONYAI_WEBAPI_URL: webApiUrl,
        },
    });
    let createdKnowledgeBase: KnowledgeBase | null = null;
    let createdDocument: KnowledgeBaseDocument | null = null;

    try {
        const page = await application.firstWindow();
        await expect(page.getByPlaceholder("请输入账号")).toBeEnabled({
            timeout: 30_000,
        });
        await page.getByPlaceholder("请输入账号").fill(username);
        await page.getByPlaceholder("请输入密码").fill(password);
        await page.getByRole("button", { name: /登\s*录/ }).click();

        const knowledgeBaseNavigation = page.getByRole("button", {
            name: /知识库/,
        });
        await expect(knowledgeBaseNavigation).toBeVisible({ timeout: 30_000 });
        await knowledgeBaseNavigation.dispatchEvent("click");
        await page.getByRole("button", { name: "新建知识库" }).click();
        const editor = page.getByRole("dialog", { name: "新建知识库" });
        await editor.getByLabel("名称").fill(knowledgeBaseName);
        await editor.getByLabel("描述").fill("真实跨进程知识库解析验证");
        await editor.getByRole("button", { name: /保\s*存/ }).click();

        await expect(page.getByText(knowledgeBaseName, { exact: true })).toBeVisible();
        createdKnowledgeBase = await page.evaluate(async (name) => {
            const api = (globalThis as unknown as { peonyai: PeonyAIDesktopApi }).peonyai;
            const knowledgeBases = await api.listKnowledgeBases();
            return knowledgeBases.find((item) => item.name === name) ?? null;
        }, knowledgeBaseName);
        expect(createdKnowledgeBase).not.toBeNull();

        await page
            .getByRole("button", { name: `查看 ${knowledgeBaseName}` })
            .click();
        await page
            .locator('.knowledge-base-details-page input[type="file"]')
            .setInputFiles({
                name: fileName,
                mimeType: "text/plain",
                buffer: Buffer.from(fileContent),
            });

        await expect(page.getByText(fileName, { exact: true })).toBeVisible();
        await expect(page.getByText("处理成功", { exact: true })).toBeVisible({
            timeout: 60_000,
        });
        createdDocument = await page.evaluate(async (knowledgeBaseId) => {
            const api = (globalThis as unknown as { peonyai: PeonyAIDesktopApi }).peonyai;
            const documents = await api.listKnowledgeBaseDocuments(knowledgeBaseId);
            return documents[0] ?? null;
        }, createdKnowledgeBase!.id);
        expect(createdDocument?.parseStatus).toBe("Succeeded");

        const extractedTextPath = join(
            tmpdir(),
            "inkwell",
            "uploads",
            "knowledge-base",
            createdKnowledgeBase!.ownerUserId.replaceAll("-", ""),
            createdKnowledgeBase!.id.replaceAll("-", ""),
            createdDocument!.id.replaceAll("-", ""),
            "original.txt.txt",
        );
        await expect
            .poll(async () => readFile(extractedTextPath, "utf8"), {
                timeout: 15_000,
            })
            .toContain(marker);

        await page.getByRole("button", { name: `删除 ${fileName}` }).click();
        await expect(page.getByText("尚未上传文档")).toBeVisible();
        await expect(access(extractedTextPath)).rejects.toThrow();
        createdDocument = null;
    } finally {
        if (createdKnowledgeBase) {
            const page = await application.firstWindow();
            if (createdDocument) {
                await page
                    .evaluate(
                        async ({ knowledgeBaseId, documentId }) => {
                            const api = (
                                globalThis as unknown as {
                                    peonyai: PeonyAIDesktopApi;
                                }
                            ).peonyai;
                            await api.deleteKnowledgeBaseDocument(
                                knowledgeBaseId,
                                documentId,
                            );
                        },
                        {
                            knowledgeBaseId: createdKnowledgeBase.id,
                            documentId: createdDocument.id,
                        },
                    )
                    .catch(() => undefined);
            }
            await page
                .evaluate(async (knowledgeBaseId) => {
                    const api = (
                        globalThis as unknown as { peonyai: PeonyAIDesktopApi }
                    ).peonyai;
                    await api.deleteKnowledgeBase(knowledgeBaseId);
                }, createdKnowledgeBase.id)
                .catch(() => undefined);
        }
        await application.close();
    }
});
