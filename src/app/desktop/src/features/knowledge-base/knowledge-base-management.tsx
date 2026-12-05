import {
    ArrowLeftOutlined,
    CloudUploadOutlined,
    DeleteOutlined,
    EditOutlined,
    EyeOutlined,
    PlusOutlined,
} from "@ant-design/icons";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import {
    Button,
    Empty,
    Flex,
    Form,
    Input,
    Modal,
    Table,
    Tag,
    Tooltip,
    Typography,
    Upload,
    message,
} from "antd";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import DataListPage, {
    DataListRowAction,
    DataListRowActions,
} from "../../shared/components/data-list-page";
import { desktopApi } from "../../shared/network/desktop-api";
import type {
    KnowledgeBase,
    KnowledgeBaseDocument,
    KnowledgeBaseUpsertRequest,
} from "../../shared/network/contracts";
import { useAuthStore } from "../auth/auth-store";

const formatTime = (value: string, locale: string): string =>
    new Intl.DateTimeFormat(locale, {
        year: "numeric",
        month: "2-digit",
        day: "2-digit",
        hour: "2-digit",
        minute: "2-digit",
        hour12: false,
    }).format(new Date(value));

const formatFileSize = (sizeBytes: number): string => {
    if (sizeBytes < 1024) return `${sizeBytes} B`;
    if (sizeBytes < 1024 * 1024) return `${Math.round(sizeBytes / 1024)} KB`;
    return `${(sizeBytes / (1024 * 1024)).toFixed(1)} MB`;
};

export function KnowledgeBaseManagement() {
    const { t, i18n } = useTranslation();
    const identity = useAuthStore((state) => state.identity);
    const queryClient = useQueryClient();
    const [form] = Form.useForm<KnowledgeBaseUpsertRequest>();
    const [messageApi, messageContext] = message.useMessage();
    const [modalApi, modalContext] = Modal.useModal();
    const [searchText, setSearchText] = useState("");
    const [selectedKnowledgeBase, setSelectedKnowledgeBase] =
        useState<KnowledgeBase | null>(null);
    const [editingKnowledgeBase, setEditingKnowledgeBase] =
        useState<KnowledgeBase | null>(null);
    const [editorOpen, setEditorOpen] = useState(false);
    const [saving, setSaving] = useState(false);
    const knowledgeBasesQuery = useQuery({
        queryKey: ["knowledge-bases"],
        queryFn: desktopApi.listKnowledgeBases,
    });
    const normalizedSearch = searchText.trim().toLocaleLowerCase();
    const knowledgeBases = (knowledgeBasesQuery.data ?? []).filter(
        (knowledgeBase) =>
            `${knowledgeBase.name} ${knowledgeBase.description}`
                .toLocaleLowerCase()
                .includes(normalizedSearch),
    );
    const canManage = (knowledgeBase: KnowledgeBase): boolean =>
        identity?.isAdmin === true ||
        knowledgeBase.ownerUserId === identity?.userId;

    const openEditor = (knowledgeBase: KnowledgeBase | null): void => {
        setEditingKnowledgeBase(knowledgeBase);
        form.setFieldsValue(knowledgeBase ?? { name: "", description: "" });
        setEditorOpen(true);
    };

    const saveKnowledgeBase = async (): Promise<void> => {
        const request = await form.validateFields();
        setSaving(true);
        try {
            const saved = editingKnowledgeBase
                ? await desktopApi.updateKnowledgeBase(
                      editingKnowledgeBase.id,
                      request,
                  )
                : await desktopApi.createKnowledgeBase(request);
            queryClient.setQueryData<KnowledgeBase[]>(
                ["knowledge-bases"],
                (current) =>
                    editingKnowledgeBase
                        ? current?.map((item) =>
                              item.id === saved.id ? saved : item,
                          )
                        : [saved, ...(current ?? [])],
            );
            setSelectedKnowledgeBase((current) =>
                current?.id === saved.id ? saved : current,
            );
            setEditorOpen(false);
            messageApi.success(t("knowledgeBases.messages.saved"));
        } catch {
            messageApi.error(t("knowledgeBases.messages.saveFailed"));
        } finally {
            setSaving(false);
        }
    };

    const deleteKnowledgeBase = (knowledgeBase: KnowledgeBase): void => {
        modalApi.confirm({
            title: t("knowledgeBases.deleteDialog.title", {
                name: knowledgeBase.name,
            }),
            content: t("knowledgeBases.deleteDialog.content"),
            okText: t("common.delete"),
            okButtonProps: { danger: true },
            cancelText: t("common.cancel"),
            onOk: async () => {
                await desktopApi.deleteKnowledgeBase(knowledgeBase.id);
                queryClient.setQueryData<KnowledgeBase[]>(
                    ["knowledge-bases"],
                    (current) =>
                        current?.filter((item) => item.id !== knowledgeBase.id),
                );
                setSelectedKnowledgeBase(null);
                messageApi.success(t("knowledgeBases.messages.deleted"));
            },
        });
    };

    return (
        <>
            {messageContext}
            {modalContext}
            {selectedKnowledgeBase ? (
                <KnowledgeBaseDetails
                    knowledgeBase={selectedKnowledgeBase}
                    canManage={canManage(selectedKnowledgeBase)}
                    onBack={() => setSelectedKnowledgeBase(null)}
                />
            ) : (
                <DataListPage<KnowledgeBase>
                    title={t("knowledgeBases.title")}
                    description={t("knowledgeBases.description")}
                    primaryAction={
                        <Button
                            type="primary"
                            icon={<PlusOutlined />}
                            onClick={() => openEditor(null)}
                        >
                            {t("knowledgeBases.create")}
                        </Button>
                    }
                    refreshLabel={t("knowledgeBases.refreshLabel")}
                    onRefresh={() => void knowledgeBasesQuery.refetch()}
                    refreshing={knowledgeBasesQuery.isFetching}
                    searchValue={searchText}
                    searchPlaceholder={t("knowledgeBases.searchPlaceholder")}
                    onSearchChange={setSearchText}
                    paginationResetKey={searchText}
                    dataSource={knowledgeBases}
                    rowKey="id"
                    tableScrollX={900}
                    loading={knowledgeBasesQuery.isLoading}
                    errorMessage={
                        knowledgeBasesQuery.isError
                            ? t("knowledgeBases.loadFailed")
                            : undefined
                    }
                    onRetry={() => void knowledgeBasesQuery.refetch()}
                    emptyText={t("knowledgeBases.empty")}
                    filteredEmptyText={t("knowledgeBases.filteredEmpty")}
                    isFiltered={normalizedSearch.length > 0}
                    columns={[
                        {
                            title: t("knowledgeBases.columns.name"),
                            dataIndex: "name",
                            width: 220,
                            ellipsis: true,
                        },
                        {
                            title: t("knowledgeBases.columns.description"),
                            dataIndex: "description",
                            ellipsis: true,
                        },
                        {
                            title: t("knowledgeBases.columns.owner"),
                            width: 140,
                            render: (_, knowledgeBase) =>
                                knowledgeBase.ownerUserId === identity?.userId
                                    ? t("knowledgeBases.owner.me")
                                    : t("knowledgeBases.owner.others"),
                        },
                        {
                            title: t("knowledgeBases.columns.updatedTime"),
                            dataIndex: "updatedTime",
                            width: 180,
                            render: (value: string) =>
                                formatTime(value, i18n.language),
                        },
                        {
                            title: t("knowledgeBases.columns.actions"),
                            width: 210,
                            render: (_, knowledgeBase) => (
                                <DataListRowActions>
                                    <DataListRowAction
                                        label={t(
                                            "knowledgeBases.actions.viewLabel",
                                            { name: knowledgeBase.name },
                                        )}
                                        text={t("common.view")}
                                        icon={<EyeOutlined />}
                                        onClick={() =>
                                            setSelectedKnowledgeBase(
                                                knowledgeBase,
                                            )
                                        }
                                    />
                                    <DataListRowAction
                                        label={t(
                                            "knowledgeBases.actions.editLabel",
                                            { name: knowledgeBase.name },
                                        )}
                                        text={t("common.edit")}
                                        icon={<EditOutlined />}
                                        disabled={!canManage(knowledgeBase)}
                                        onClick={() =>
                                            openEditor(knowledgeBase)
                                        }
                                    />
                                    <DataListRowAction
                                        label={t(
                                            "knowledgeBases.actions.deleteLabel",
                                            { name: knowledgeBase.name },
                                        )}
                                        text={t("common.delete")}
                                        icon={<DeleteOutlined />}
                                        danger
                                        disabled={!canManage(knowledgeBase)}
                                        onClick={() =>
                                            deleteKnowledgeBase(knowledgeBase)
                                        }
                                    />
                                </DataListRowActions>
                            ),
                        },
                    ]}
                />
            )}
            <Modal
                open={editorOpen}
                title={t(
                    editingKnowledgeBase
                        ? "knowledgeBases.editor.editTitle"
                        : "knowledgeBases.editor.createTitle",
                )}
                okText={t("common.save")}
                cancelText={t("common.cancel")}
                confirmLoading={saving}
                onOk={() => void saveKnowledgeBase()}
                onCancel={() => setEditorOpen(false)}
                destroyOnHidden
            >
                <Form form={form} layout="vertical">
                    <Form.Item
                        name="name"
                        label={t("knowledgeBases.editor.name")}
                        rules={[
                            {
                                required: true,
                                max: 100,
                                message: t(
                                    "knowledgeBases.editor.nameRequired",
                                ),
                            },
                        ]}
                    >
                        <Input maxLength={100} />
                    </Form.Item>
                    <Form.Item
                        name="description"
                        label={t("knowledgeBases.editor.description")}
                        rules={[{ max: 500 }]}
                    >
                        <Input.TextArea rows={4} maxLength={500} showCount />
                    </Form.Item>
                </Form>
            </Modal>
        </>
    );
}

function KnowledgeBaseDetails({
    knowledgeBase,
    canManage,
    onBack,
}: {
    knowledgeBase: KnowledgeBase;
    canManage: boolean;
    onBack: () => void;
}) {
    const { t } = useTranslation();
    const queryClient = useQueryClient();
    const [messageApi, messageContext] = message.useMessage();
    const [deletingId, setDeletingId] = useState<string | null>(null);
    const documentsQuery = useQuery({
        queryKey: ["knowledge-base-documents", knowledgeBase.id],
        queryFn: () => desktopApi.listKnowledgeBaseDocuments(knowledgeBase.id),
        refetchInterval: (query) =>
            query.state.data?.some(
                (document) =>
                    document.parseStatus === "Pending" ||
                    document.parseStatus === "Processing",
            )
                ? 1_500
                : false,
    });

    const uploadDocument = async (file: File): Promise<void> => {
        try {
            await desktopApi.uploadKnowledgeBaseDocument(knowledgeBase.id, {
                name: file.name,
                contentType: file.type || "application/octet-stream",
                bytes: new Uint8Array(await file.arrayBuffer()),
            });
            await queryClient.invalidateQueries({
                queryKey: ["knowledge-base-documents", knowledgeBase.id],
            });
            messageApi.success(t("knowledgeBases.documents.uploaded"));
        } catch {
            messageApi.error(t("knowledgeBases.documents.uploadFailed"));
        }
    };

    const deleteDocument = async (documentId: string): Promise<void> => {
        setDeletingId(documentId);
        try {
            await desktopApi.deleteKnowledgeBaseDocument(
                knowledgeBase.id,
                documentId,
            );
            await queryClient.invalidateQueries({
                queryKey: ["knowledge-base-documents", knowledgeBase.id],
            });
            messageApi.success(t("knowledgeBases.documents.deleted"));
        } catch {
            messageApi.error(t("knowledgeBases.documents.deleteFailed"));
        } finally {
            setDeletingId(null);
        }
    };

    return (
        <main className="knowledge-base-details-page">
            {messageContext}
            <header className="knowledge-base-details-header">
                <Flex align="flex-start" gap={12}>
                    <Button
                        type="text"
                        icon={<ArrowLeftOutlined />}
                        aria-label={t("knowledgeBases.details.back")}
                        onClick={onBack}
                    />
                    <div>
                        <Typography.Title level={4}>
                            {knowledgeBase.name}
                        </Typography.Title>
                        <Typography.Text type="secondary">
                            {knowledgeBase.description}
                        </Typography.Text>
                    </div>
                </Flex>
                {canManage && (
                    <Upload
                        accept=".pdf,.docx,.xlsx,.pptx,.md,.txt"
                        showUploadList={false}
                        beforeUpload={(file) => {
                            void uploadDocument(file);
                            return false;
                        }}
                    >
                        <Button type="primary" icon={<CloudUploadOutlined />}>
                            {t("knowledgeBases.documents.upload")}
                        </Button>
                    </Upload>
                )}
            </header>
            <Table<KnowledgeBaseDocument>
                rowKey="id"
                loading={documentsQuery.isLoading}
                dataSource={documentsQuery.data ?? []}
                pagination={{ pageSize: 20, showSizeChanger: false }}
                locale={{
                    emptyText: (
                        <Empty
                            image={Empty.PRESENTED_IMAGE_SIMPLE}
                            description={t("knowledgeBases.documents.empty")}
                        />
                    ),
                }}
                columns={[
                    {
                        title: t("knowledgeBases.documents.columns.name"),
                        dataIndex: "fileName",
                        ellipsis: true,
                    },
                    {
                        title: t("knowledgeBases.documents.columns.type"),
                        dataIndex: "contentType",
                        width: 220,
                        ellipsis: true,
                    },
                    {
                        title: t("knowledgeBases.documents.columns.size"),
                        dataIndex: "sizeBytes",
                        width: 100,
                        render: (value: number) => formatFileSize(value),
                    },
                    {
                        title: t("knowledgeBases.documents.columns.status"),
                        dataIndex: "parseStatus",
                        width: 130,
                        render: (
                            status: KnowledgeBaseDocument["parseStatus"],
                            document,
                        ) => (
                            <Tooltip
                                title={document.failureReason ?? undefined}
                            >
                                <Tag
                                    color={
                                        status === "Succeeded"
                                            ? "success"
                                            : status === "Failed"
                                              ? "error"
                                              : "processing"
                                    }
                                >
                                    {t(
                                        `knowledgeBases.documents.statuses.${status}`,
                                    )}
                                </Tag>
                            </Tooltip>
                        ),
                    },
                    {
                        title: t("knowledgeBases.documents.columns.actions"),
                        width: 80,
                        render: (_, document) =>
                            canManage ? (
                                <Tooltip
                                    title={t(
                                        "knowledgeBases.documents.deleteLabel",
                                        { name: document.fileName },
                                    )}
                                >
                                    <Button
                                        type="text"
                                        danger
                                        icon={<DeleteOutlined />}
                                        loading={deletingId === document.id}
                                        aria-label={t(
                                            "knowledgeBases.documents.deleteLabel",
                                            { name: document.fileName },
                                        )}
                                        onClick={() =>
                                            void deleteDocument(document.id)
                                        }
                                    />
                                </Tooltip>
                            ) : null,
                    },
                ]}
            />
        </main>
    );
}
