import {
    Fragment,
    useEffect,
    useRef,
    useState,
    type CSSProperties,
} from "react";
import {
    Button,
    Empty,
    Flex,
    Form,
    Input,
    List,
    Modal,
    Pagination,
    Select,
    Space,
    Table,
    Tabs,
    Tag,
    Tooltip,
    Typography,
    Upload,
    message,
    theme as antdTheme,
} from "antd";
import {
    ArrowLeftOutlined,
    CheckOutlined,
    CloseOutlined,
    DeleteOutlined,
    DownloadOutlined,
    EyeOutlined,
    FileAddOutlined,
    FileTextOutlined,
    InboxOutlined,
    LoadingOutlined,
    ClockCircleOutlined,
    PlusOutlined,
    ReloadOutlined,
    SearchOutlined,
    ExperimentOutlined,
} from "@ant-design/icons";
import ResourceListPage, {
    ResourceRowAction,
    ResourceRowActions,
} from "../components/ResourceListPage";

type ProcessingStatus = "waiting" | "processing" | "succeeded" | "failed";
type ProcessingStage = "upload" | "textParsing" | "vectorization";

interface DocumentProcessing {
    upload: ProcessingStatus;
    textParsing: ProcessingStatus;
    vectorization: ProcessingStatus;
    failedStage?: ProcessingStage;
    failureReason?: string;
}

interface KnowledgeDocument {
    key: string;
    name: string;
    type: "PDF" | "Word" | "Markdown" | "Text";
    size: string;
    processing: DocumentProcessing;
    uploadedTime: string;
}

interface KnowledgeBaseItem {
    key: string;
    name: string;
    description: string;
    owner: string;
    references: number;
    updatedTime: string;
    documents: KnowledgeDocument[];
}

const CURRENT_USER = "alice";
const DOCUMENT_PAGE_SIZE = 10;

const RETRIEVAL_RESULTS = [
    {
        key: "refund-policy",
        source: "Peony AI企业版客户服务保障范围与特殊场景退款处理政策（2026年第三季度修订版）.docx",
        chunk: "切片 12",
        score: 92,
        content:
            "企业版客户在服务连续不可用超过合同约定时长、重复计费或已确认的重大功能缺失场景下，可以提交退款申请。申请应附订单号和问题发生时间。",
    },
    {
        key: "service-policy",
        source: "产品功能手册.pdf",
        chunk: "切片 37",
        score: 84,
        content:
            "退款申请由客户成功团队受理，通常在 3 个工作日内完成材料核验。符合条件的款项原路退回，到账时间以支付渠道为准。",
    },
    {
        key: "release-notes",
        source: "2026-Q3-release-notes.md",
        chunk: "切片 8",
        score: 71,
        content:
            "2026 年第三季度更新了企业版服务保障说明，并补充特殊场景的工单升级和退款审批流程。",
    },
];

const COMPLETE_PROCESSING: DocumentProcessing = {
    upload: "succeeded",
    textParsing: "succeeded",
    vectorization: "succeeded",
};

const ADDITIONAL_PRODUCT_DOCUMENTS: KnowledgeDocument[] = [
    ["管理员操作手册.pdf", "PDF", "5.2 MB"],
    ["工作空间初始化指南.docx", "Word", "1.1 MB"],
    ["模型接入配置参考.md", "Markdown", "72 KB"],
    ["客户工单分类规则.txt", "Text", "46 KB"],
    ["Agent发布与版本回滚指南.pdf", "PDF", "3.9 MB"],
    ["团队成员权限说明.docx", "Word", "684 KB"],
    ["公共API错误码参考.md", "Markdown", "58 KB"],
    ["客服敏感词与升级策略.txt", "Text", "104 KB"],
    ["模型用量与成本优化指南.pdf", "PDF", "7.3 MB"],
    ["知识库内容维护规范.docx", "Word", "892 KB"],
    ["桌面端快捷操作说明.md", "Markdown", "35 KB"],
    ["服务区域与支持时段.txt", "Text", "24 KB"],
    ["企业版采购流程说明.pdf", "PDF", "2.6 MB"],
    ["客户数据导入模板说明.docx", "Word", "1.4 MB"],
    ["审计与追踪字段参考.md", "Markdown", "81 KB"],
    ["售前方案常用术语表.txt", "Text", "52 KB"],
].map(([name, type, size], index) => ({
    key: `product-document-${index + 13}`,
    name,
    type: type as KnowledgeDocument["type"],
    size,
    processing: COMPLETE_PROCESSING,
    uploadedTime: `2026-08-${String(17 - index).padStart(2, "0")} 10:20`,
}));

const CORE_KNOWLEDGE_BASES: KnowledgeBaseItem[] = [
    {
        key: "product-handbook",
        name: "产品与服务手册",
        description: "客服与售前 Agent 共用的产品能力、套餐和服务政策资料。",
        owner: CURRENT_USER,
        references: 3,
        updatedTime: "2026-08-24 15:40",
        documents: [
            {
                key: "product-guide",
                name: "产品功能手册.pdf",
                type: "PDF",
                size: "8.4 MB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-24 15:40",
            },
            {
                key: "service-policy",
                name: "Peony AI企业版客户服务保障范围与特殊场景退款处理政策（2026年第三季度修订版）.docx",
                type: "Word",
                size: "1.2 MB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-23 10:18",
            },
            {
                key: "release-notes",
                name: "2026-Q3-release-notes.md",
                type: "Markdown",
                size: "86 KB",
                processing: {
                    upload: "succeeded",
                    textParsing: "succeeded",
                    vectorization: "processing",
                },
                uploadedTime: "2026-08-24 15:38",
            },
            {
                key: "api-integration-guide",
                name: "API接入与身份认证指南.pdf",
                type: "PDF",
                size: "4.6 MB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-22 18:06",
            },
            {
                key: "deployment-network",
                name: "私有化部署网络与防火墙配置说明.docx",
                type: "Word",
                size: "986 KB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-22 14:30",
            },
            {
                key: "service-level",
                name: "企业版服务等级协议-SLA.md",
                type: "Markdown",
                size: "64 KB",
                processing: {
                    upload: "succeeded",
                    textParsing: "processing",
                    vectorization: "waiting",
                },
                uploadedTime: "2026-08-22 11:45",
            },
            {
                key: "customer-success-playbook",
                name: "客户成功团队标准服务流程.pdf",
                type: "PDF",
                size: "6.2 MB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-21 17:12",
            },
            {
                key: "frequently-asked-questions",
                name: "常见问题与标准回复话术.txt",
                type: "Text",
                size: "128 KB",
                processing: {
                    upload: "processing",
                    textParsing: "waiting",
                    vectorization: "waiting",
                },
                uploadedTime: "2026-08-21 16:55",
            },
            {
                key: "security-compliance",
                name: "数据安全、隐私与合规白皮书（亚太地区版）.pdf",
                type: "PDF",
                size: "12.8 MB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-20 09:40",
            },
            {
                key: "billing-rules",
                name: "套餐计费规则与用量核算说明.docx",
                type: "Word",
                size: "756 KB",
                processing: {
                    upload: "succeeded",
                    textParsing: "failed",
                    vectorization: "waiting",
                    failedStage: "textParsing",
                    failureReason: "文档中的部分嵌入对象无法读取。",
                },
                uploadedTime: "2026-08-19 13:20",
            },
            {
                key: "go-live-checklist",
                name: "生产环境上线前检查清单.md",
                type: "Markdown",
                size: "38 KB",
                processing: {
                    upload: "succeeded",
                    textParsing: "succeeded",
                    vectorization: "failed",
                    failedStage: "vectorization",
                    failureReason: "Embedding 服务暂时不可用。",
                },
                uploadedTime: "2026-08-18 19:08",
            },
            {
                key: "legacy-feature-map",
                name: "历史版本功能差异对照表.txt",
                type: "Text",
                size: "92 KB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-18 10:36",
            },
            ...ADDITIONAL_PRODUCT_DOCUMENTS,
        ],
    },
    {
        key: "legal-templates",
        name: "法务合同资料",
        description: "标准合同模板、审查规则和风险条款示例。",
        owner: "bob",
        references: 2,
        updatedTime: "2026-08-21 09:16",
        documents: [
            {
                key: "contract-rules",
                name: "合同审查规则.pdf",
                type: "PDF",
                size: "3.7 MB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-21 09:16",
            },
            {
                key: "supplier-template",
                name: "供应商协议模板.docx",
                type: "Word",
                size: "744 KB",
                processing: {
                    upload: "succeeded",
                    textParsing: "failed",
                    vectorization: "waiting",
                    failedStage: "textParsing",
                    failureReason: "文档已加密，无法读取正文。",
                },
                uploadedTime: "2026-08-21 09:14",
            },
        ],
    },
    {
        key: "engineering-playbook",
        name: "研发工程手册",
        description: "研发流程、编码规范、故障响应和发布检查清单。",
        owner: CURRENT_USER,
        references: 1,
        updatedTime: "2026-08-18 17:05",
        documents: [
            {
                key: "incident-guide",
                name: "incident-response.md",
                type: "Markdown",
                size: "42 KB",
                processing: COMPLETE_PROCESSING,
                uploadedTime: "2026-08-18 17:05",
            },
        ],
    },
];

const INITIAL_KNOWLEDGE_BASES: KnowledgeBaseItem[] = [
    ...CORE_KNOWLEDGE_BASES,
    ...Array.from(
        { length: 20 },
        (_, index): KnowledgeBaseItem => ({
            key: `knowledge-base-${index + 1}`,
            name:
                ["市场研究资料", "客户支持资料", "项目交付规范"][index % 3] +
                ` ${index + 1}`,
            description: [
                "汇总团队可复用的业务背景与事实资料。",
                "供 Agent 检索的标准流程与常见问题。",
                "沉淀项目执行过程中的模板和规范。",
            ][index % 3],
            owner:
                index % 3 === 0
                    ? CURRENT_USER
                    : index % 3 === 1
                      ? "bob"
                      : "carol",
            references: index % 5,
            updatedTime: `2026-07-${String(28 - (index % 20)).padStart(2, "0")} 11:20`,
            documents: Array.from(
                { length: (index % 4) + 1 },
                (_, documentIndex) => ({
                    key: `document-${index}-${documentIndex}`,
                    name: `参考资料-${documentIndex + 1}.${documentIndex % 2 === 0 ? "pdf" : "md"}`,
                    type: documentIndex % 2 === 0 ? "PDF" : "Markdown",
                    size: documentIndex % 2 === 0 ? "2.1 MB" : "28 KB",
                    processing: COMPLETE_PROCESSING,
                    uploadedTime: `2026-07-${String(28 - (index % 20)).padStart(2, "0")} 11:20`,
                }),
            ),
        }),
    ),
];

const STAGE_LABELS: Record<ProcessingStage, string> = {
    upload: "上传",
    textParsing: "解析",
    vectorization: "向量化",
};

function getStageTitle(stage: ProcessingStage, status: ProcessingStatus) {
    if (status === "succeeded") return `${STAGE_LABELS[stage]}成功`;
    if (status === "processing") return `${STAGE_LABELS[stage]}中`;
    if (status === "failed") return `${STAGE_LABELS[stage]}失败`;
    return `等待${STAGE_LABELS[stage]}`;
}

function getStageIcon(status: ProcessingStatus) {
    if (status === "succeeded") return <CheckOutlined />;
    if (status === "processing") return <LoadingOutlined spin />;
    if (status === "waiting") return <ClockCircleOutlined />;
    return <CloseOutlined />;
}

function DocumentProcessingSteps({
    document,
}: {
    document: KnowledgeDocument;
}) {
    const { token } = antdTheme.useToken();
    const stages: ProcessingStage[] = [
        "upload",
        "textParsing",
        "vectorization",
    ];
    const processingThemeStyle = {
        "--peonyai-process-success": token.colorSuccess,
        "--peonyai-process-success-bg": token.colorSuccessBg,
        "--peonyai-process-active": token.colorPrimary,
        "--peonyai-process-active-bg": token.colorPrimaryBg,
        "--peonyai-process-error": token.colorError,
        "--peonyai-process-error-bg": token.colorErrorBg,
        "--peonyai-process-wait": token.colorTextTertiary,
        "--peonyai-process-wait-bg": token.colorFillQuaternary,
        "--peonyai-process-line": token.colorBorderSecondary,
        "--peonyai-process-text": token.colorTextSecondary,
    } as CSSProperties;

    return (
        <div
            className="peonyai-document-processing"
            style={processingThemeStyle}
            aria-label={stages
                .map((stage) =>
                    getStageTitle(stage, document.processing[stage]),
                )
                .join("，")}
        >
            {stages.map((stage, index) => {
                const status = document.processing[stage];
                const title = getStageTitle(stage, status);
                const tooltipTitle =
                    document.processing.failedStage === stage
                        ? `${title}：${document.processing.failureReason}`
                        : title;
                return (
                    <Fragment key={stage}>
                        <Tooltip title={tooltipTitle}>
                            <span
                                className={`peonyai-document-stage ${status}`}
                                aria-label={title}
                            >
                                <span className="peonyai-document-stage-icon">
                                    {getStageIcon(status)}
                                </span>
                                <span className="peonyai-document-stage-label">
                                    {STAGE_LABELS[stage]}
                                </span>
                            </span>
                        </Tooltip>
                        {index < stages.length - 1 && (
                            <span
                                className={`peonyai-document-stage-line${status === "succeeded" ? " completed" : ""}`}
                                aria-hidden="true"
                            />
                        )}
                    </Fragment>
                );
            })}
        </div>
    );
}

function DocumentName({ name }: { name: string }) {
    const extensionStart = name.lastIndexOf(".");
    const hasExtension = extensionStart > 0;
    const baseName = hasExtension ? name.slice(0, extensionStart) : name;
    const extension = hasExtension ? name.slice(extensionStart) : "";

    return (
        <Tooltip title={name} placement="topLeft">
            <span className="peonyai-document-name" aria-label={name}>
                <span className="peonyai-document-name-base">{baseName}</span>
                {extension && (
                    <span className="peonyai-document-name-extension">
                        {extension}
                    </span>
                )}
            </span>
        </Tooltip>
    );
}

export default function KnowledgeBaseListPage({
    isAdmin,
}: {
    isAdmin: boolean;
}) {
    const { token } = antdTheme.useToken();
    const [knowledgeBases, setKnowledgeBases] = useState(
        INITIAL_KNOWLEDGE_BASES,
    );
    const [searchText, setSearchText] = useState("");
    const [owner, setOwner] = useState("all");
    const [selectedKnowledgeBase, setSelectedKnowledgeBase] =
        useState<KnowledgeBaseItem | null>(null);
    const [detailTab, setDetailTab] = useState("documents");
    const [documentPage, setDocumentPage] = useState(1);
    const [documentTableBodyHeight, setDocumentTableBodyHeight] = useState(320);
    const [documentSearchText, setDocumentSearchText] = useState("");
    const [retrievalQuery, setRetrievalQuery] =
        useState("企业版客户在哪些情况下可以申请退款？");
    const [retrievalRan, setRetrievalRan] = useState(true);
    const [parsedDocument, setParsedDocument] =
        useState<KnowledgeDocument | null>(null);
    const documentTableViewportRef = useRef<HTMLDivElement>(null);
    const [createOpen, setCreateOpen] = useState(false);
    const [uploadOpen, setUploadOpen] = useState(false);
    const [uploadSelected, setUploadSelected] = useState(false);
    const [createForm] = Form.useForm<{ name: string; description: string }>();
    const [messageApi, messageContextHolder] = message.useMessage();
    const [modalApi, modalContextHolder] = Modal.useModal();

    const canManage = (knowledgeBase: KnowledgeBaseItem) =>
        isAdmin || knowledgeBase.owner === CURRENT_USER;
    const filteredKnowledgeBases = knowledgeBases.filter((knowledgeBase) => {
        const matchesText =
            `${knowledgeBase.name} ${knowledgeBase.description} ${knowledgeBase.owner}`
                .toLowerCase()
                .includes(searchText.trim().toLowerCase());
        const matchesOwner =
            owner === "all" ||
            (owner === "mine"
                ? knowledgeBase.owner === CURRENT_USER
                : knowledgeBase.owner !== CURRENT_USER);
        return matchesText && matchesOwner;
    });
    const filteredDocuments = selectedKnowledgeBase
        ? selectedKnowledgeBase.documents.filter((document) =>
              document.name
                  .toLowerCase()
                  .includes(documentSearchText.trim().toLowerCase()),
          )
        : [];

    useEffect(() => {
        const viewport = documentTableViewportRef.current;
        if (!viewport || detailTab !== "documents") return;

        const updateTableBodyHeight = () => {
            const headerHeight =
                viewport
                    .querySelector(".ant-table-thead")
                    ?.getBoundingClientRect().height ?? 55;
            setDocumentTableBodyHeight(
                Math.max(120, Math.floor(viewport.clientHeight - headerHeight)),
            );
        };
        const observer = new ResizeObserver(updateTableBodyHeight);
        observer.observe(viewport);
        updateTableBodyHeight();
        return () => observer.disconnect();
    }, [detailTab, selectedKnowledgeBase]);

    const updateKnowledgeBase = (updated: KnowledgeBaseItem) => {
        setKnowledgeBases((current) =>
            current.map((item) => (item.key === updated.key ? updated : item)),
        );
        setSelectedKnowledgeBase(updated);
    };

    const createKnowledgeBase = async () => {
        const values = await createForm.validateFields();
        const created: KnowledgeBaseItem = {
            key: `knowledge-base-${Date.now()}`,
            name: values.name,
            description: values.description,
            owner: CURRENT_USER,
            references: 0,
            updatedTime: "刚刚",
            documents: [],
        };
        setKnowledgeBases((current) => [created, ...current]);
        setCreateOpen(false);
        createForm.resetFields();
        setSelectedKnowledgeBase(created);
        messageApi.success("知识库已创建");
    };

    const addDocument = () => {
        if (!selectedKnowledgeBase || !uploadSelected) return;
        const uploaded: KnowledgeDocument = {
            key: `document-${Date.now()}`,
            name: "新员工入职指南.pdf",
            type: "PDF",
            size: "2.8 MB",
            processing: {
                upload: "succeeded",
                textParsing: "waiting",
                vectorization: "waiting",
            },
            uploadedTime: "刚刚",
        };
        updateKnowledgeBase({
            ...selectedKnowledgeBase,
            updatedTime: "刚刚",
            documents: [uploaded, ...selectedKnowledgeBase.documents],
        });
        setUploadOpen(false);
        setUploadSelected(false);
        setDocumentPage(1);
        messageApi.success("文档上传成功，已加入文本解析队列");
    };

    const retryDocument = (document: KnowledgeDocument) => {
        if (!selectedKnowledgeBase) return;
        const failedStage = document.processing.failedStage;
        if (!failedStage) return;
        updateKnowledgeBase({
            ...selectedKnowledgeBase,
            documents: selectedKnowledgeBase.documents.map((item) =>
                item.key === document.key
                    ? {
                          ...item,
                          processing: {
                              ...item.processing,
                              [failedStage]: "processing",
                              failedStage: undefined,
                              failureReason: undefined,
                          },
                      }
                    : item,
            ),
        });
        messageApi.success(`已重新开始${STAGE_LABELS[failedStage]}`);
    };

    const deleteDocument = (document: KnowledgeDocument) => {
        if (!selectedKnowledgeBase) return;
        updateKnowledgeBase({
            ...selectedKnowledgeBase,
            updatedTime: "刚刚",
            documents: selectedKnowledgeBase.documents.filter(
                (item) => item.key !== document.key,
            ),
        });
        messageApi.success("文档已删除");
    };

    const deleteKnowledgeBase = (knowledgeBase: KnowledgeBaseItem) => {
        modalApi.confirm({
            title: `删除「${knowledgeBase.name}」`,
            content: `该知识库包含 ${knowledgeBase.documents.length} 个文档，并被 ${knowledgeBase.references} 个 Agent 引用。删除后将从这些 Agent 的后续版本中移除，操作不可恢复。`,
            okText: "确认删除",
            okButtonProps: { danger: true },
            cancelText: "取消",
            onOk: () => {
                setKnowledgeBases((current) =>
                    current.filter((item) => item.key !== knowledgeBase.key),
                );
                setSelectedKnowledgeBase(null);
                messageApi.success("知识库已删除");
            },
        });
    };

    return (
        <>
            {messageContextHolder}
            {modalContextHolder}
            {!selectedKnowledgeBase ? (
                <ResourceListPage<KnowledgeBaseItem>
                    title="知识库"
                    description="集中管理可复用的知识资料。Agent 从这里选择知识库并挂载，不在 Agent 配置中重复上传文档。"
                    primaryAction={
                        <Button
                            type="primary"
                            icon={<PlusOutlined />}
                            onClick={() => setCreateOpen(true)}
                        >
                            新建知识库
                        </Button>
                    }
                    filters={
                        <Select
                            value={owner}
                            onChange={setOwner}
                            style={{ width: 132 }}
                            options={[
                                { value: "all", label: "全部归属" },
                                { value: "mine", label: "我创建的" },
                                { value: "others", label: "其他成员" },
                            ]}
                        />
                    }
                    refreshLabel="刷新知识库"
                    searchValue={searchText}
                    searchPlaceholder="搜索名称、描述或所有者"
                    onSearchChange={setSearchText}
                    paginationResetKey={`${searchText}:${owner}`}
                    dataSource={filteredKnowledgeBases}
                    rowKey="key"
                    tableScrollX={960}
                    columns={[
                        {
                            title: "名称",
                            dataIndex: "name",
                            width: 190,
                            ellipsis: true,
                        },
                        {
                            title: "描述",
                            dataIndex: "description",
                            ellipsis: true,
                        },
                        { title: "所有者", dataIndex: "owner", width: 100 },
                        {
                            title: "文档",
                            key: "documents",
                            width: 92,
                            render: (_, item) => `${item.documents.length} 个`,
                        },
                        {
                            title: "Agent 引用",
                            dataIndex: "references",
                            width: 104,
                            render: (value: number) => `${value} 个`,
                        },
                        {
                            title: "更新时间",
                            dataIndex: "updatedTime",
                            width: 162,
                        },
                        {
                            title: "操作",
                            key: "actions",
                            width: 170,
                            fixed: "right",
                            align: "center",
                            className: "peonyai-action-column",
                            render: (_, item) => (
                                <ResourceRowActions>
                                    <ResourceRowAction
                                        label={`查看 ${item.name}`}
                                        text="查看"
                                        icon={<EyeOutlined />}
                                        onClick={() => {
                                            setDetailTab("documents");
                                            setDocumentPage(1);
                                            setDocumentSearchText("");
                                            setSelectedKnowledgeBase(item);
                                        }}
                                    />
                                    <ResourceRowAction
                                        label={`删除 ${item.name}`}
                                        text="删除"
                                        icon={<DeleteOutlined />}
                                        danger
                                        disabled={!canManage(item)}
                                        onClick={() =>
                                            deleteKnowledgeBase(item)
                                        }
                                    />
                                </ResourceRowActions>
                            ),
                        },
                    ]}
                />
            ) : (
                <div className="peonyai-knowledge-detail-page">
                    <div className="peonyai-agent-details-identity">
                        <Tooltip title="返回知识库">
                            <Button
                                className="peonyai-knowledge-detail-back"
                                type="text"
                                aria-label="返回知识库"
                                icon={<ArrowLeftOutlined />}
                                onClick={() => setSelectedKnowledgeBase(null)}
                            />
                        </Tooltip>
                        <div className="peonyai-agent-details-identity-copy">
                            <Flex align="center" gap={8} wrap>
                                <Typography.Title
                                    level={4}
                                    style={{ margin: 0 }}
                                >
                                    {selectedKnowledgeBase.name}
                                </Typography.Title>
                                <Tag>
                                    {selectedKnowledgeBase.documents.length}{" "}
                                    个文档
                                </Tag>
                                <Tag>
                                    {selectedKnowledgeBase.references} 个 Agent
                                    引用
                                </Tag>
                            </Flex>
                            <Typography.Paragraph
                                type="secondary"
                                style={{ margin: "6px 0 0" }}
                            >
                                {selectedKnowledgeBase.description}
                            </Typography.Paragraph>
                            <Space
                                className="peonyai-knowledge-detail-meta"
                                size={16}
                                wrap
                            >
                                <Typography.Text type="secondary">
                                    所有者：{selectedKnowledgeBase.owner}
                                </Typography.Text>
                                <Typography.Text type="secondary">
                                    更新时间：
                                    {selectedKnowledgeBase.updatedTime}
                                </Typography.Text>
                            </Space>
                        </div>
                        <Button
                            className="peonyai-knowledge-detail-upload"
                            type="primary"
                            icon={
                                <FileAddOutlined
                                    style={{
                                        color: token.colorTextLightSolid,
                                    }}
                                />
                            }
                            disabled={!canManage(selectedKnowledgeBase)}
                            onClick={() => setUploadOpen(true)}
                        >
                            上传文档
                        </Button>
                    </div>

                    <div className="peonyai-agent-details-content">
                        <Tabs
                            activeKey={detailTab}
                            onChange={setDetailTab}
                            items={[
                                {
                                    key: "documents",
                                    label: "文档",
                                    icon: <FileTextOutlined />,
                                },
                                {
                                    key: "retrieval",
                                    label: "检索测试",
                                    icon: <ExperimentOutlined />,
                                },
                            ]}
                        />
                        {detailTab === "documents" ? (
                            <section className="peonyai-agent-details-section peonyai-document-list-section">
                                <div className="peonyai-resource-toolbar">
                                    <Space className="peonyai-resource-actions">
                                        <Tooltip title="刷新">
                                            <Button
                                                aria-label="刷新文档"
                                                icon={<ReloadOutlined />}
                                            />
                                        </Tooltip>
                                        <Input
                                            allowClear
                                            prefix={<SearchOutlined />}
                                            placeholder="搜索文件名"
                                            aria-label="搜索文件名"
                                            value={documentSearchText}
                                            onChange={(event) => {
                                                setDocumentSearchText(
                                                    event.target.value,
                                                );
                                                setDocumentPage(1);
                                            }}
                                            style={{ width: 280 }}
                                        />
                                    </Space>
                                </div>
                                {filteredDocuments.length === 0 ? (
                                    <Empty
                                        image={Empty.PRESENTED_IMAGE_SIMPLE}
                                        description={
                                            documentSearchText
                                                ? "没有匹配的文档"
                                                : "还没有任何文档"
                                        }
                                    />
                                ) : (
                                    <div
                                        ref={documentTableViewportRef}
                                        className="peonyai-resource-table peonyai-document-table"
                                    >
                                        <Table<KnowledgeDocument>
                                            className="peonyai-resource-table-content"
                                            tableLayout="fixed"
                                            rowKey="key"
                                            pagination={false}
                                            scroll={{
                                                x: 900,
                                                y: documentTableBodyHeight,
                                            }}
                                            dataSource={filteredDocuments.slice(
                                                (documentPage - 1) *
                                                    DOCUMENT_PAGE_SIZE,
                                                documentPage *
                                                    DOCUMENT_PAGE_SIZE,
                                            )}
                                            columns={[
                                                {
                                                    title: "名称",
                                                    dataIndex: "name",
                                                    width: 220,
                                                    render: (name: string) => (
                                                        <DocumentName
                                                            name={name}
                                                        />
                                                    ),
                                                },
                                                {
                                                    title: "类型",
                                                    dataIndex: "type",
                                                    width: 76,
                                                },
                                                {
                                                    title: "大小",
                                                    dataIndex: "size",
                                                    width: 82,
                                                },
                                                {
                                                    title: "处理进度",
                                                    key: "processing",
                                                    width: 246,
                                                    render: (_, document) => (
                                                        <DocumentProcessingSteps
                                                            document={document}
                                                        />
                                                    ),
                                                },
                                                {
                                                    title: "操作",
                                                    key: "actions",
                                                    width: 152,
                                                    align: "center",
                                                    render: (_, document) => (
                                                        <Space size={4}>
                                                            {document.processing
                                                                .failedStage && (
                                                                <Tooltip
                                                                    title={`重试${STAGE_LABELS[document.processing.failedStage]}`}
                                                                >
                                                                    <Button
                                                                        type="text"
                                                                        size="small"
                                                                        aria-label={`重试${STAGE_LABELS[document.processing.failedStage]} ${document.name}`}
                                                                        icon={
                                                                            <ReloadOutlined />
                                                                        }
                                                                        onClick={() =>
                                                                            retryDocument(
                                                                                document,
                                                                            )
                                                                        }
                                                                    />
                                                                </Tooltip>
                                                            )}
                                                            <Tooltip title="查看解析内容">
                                                                <Button
                                                                    type="text"
                                                                    size="small"
                                                                    aria-label={`查看解析内容 ${document.name}`}
                                                                    icon={
                                                                        <EyeOutlined />
                                                                    }
                                                                    disabled={
                                                                        document
                                                                            .processing
                                                                            .textParsing !==
                                                                        "succeeded"
                                                                    }
                                                                    onClick={() =>
                                                                        setParsedDocument(
                                                                            document,
                                                                        )
                                                                    }
                                                                />
                                                            </Tooltip>
                                                            <Tooltip title="下载源文件">
                                                                <Button
                                                                    type="text"
                                                                    size="small"
                                                                    aria-label={`下载源文件 ${document.name}`}
                                                                    icon={
                                                                        <DownloadOutlined />
                                                                    }
                                                                    disabled={
                                                                        document
                                                                            .processing
                                                                            .upload !==
                                                                        "succeeded"
                                                                    }
                                                                    onClick={() =>
                                                                        messageApi.success(
                                                                            `${document.name} 已开始下载`,
                                                                        )
                                                                    }
                                                                />
                                                            </Tooltip>
                                                            <Tooltip title="删除文档">
                                                                <Button
                                                                    type="text"
                                                                    size="small"
                                                                    danger
                                                                    aria-label={`删除 ${document.name}`}
                                                                    icon={
                                                                        <DeleteOutlined />
                                                                    }
                                                                    disabled={
                                                                        !canManage(
                                                                            selectedKnowledgeBase,
                                                                        )
                                                                    }
                                                                    onClick={() =>
                                                                        deleteDocument(
                                                                            document,
                                                                        )
                                                                    }
                                                                />
                                                            </Tooltip>
                                                        </Space>
                                                    ),
                                                },
                                            ]}
                                        />
                                    </div>
                                )}
                                {filteredDocuments.length > 0 && (
                                    <div className="peonyai-resource-pagination peonyai-document-pagination">
                                        <Typography.Text type="secondary">
                                            共 {filteredDocuments.length} 个文档
                                        </Typography.Text>
                                        <Pagination
                                            size="small"
                                            current={documentPage}
                                            pageSize={DOCUMENT_PAGE_SIZE}
                                            total={filteredDocuments.length}
                                            showSizeChanger={false}
                                            onChange={setDocumentPage}
                                        />
                                    </div>
                                )}
                            </section>
                        ) : (
                            <section className="peonyai-agent-details-section peonyai-knowledge-tab-panel">
                                <Input.TextArea
                                    rows={4}
                                    value={retrievalQuery}
                                    onChange={(event) => {
                                        setRetrievalQuery(event.target.value);
                                        setRetrievalRan(false);
                                    }}
                                    placeholder="输入真实问题，检查向量检索返回的切片与相关性。"
                                    aria-label="检索测试问题"
                                />
                                <Button
                                    type="primary"
                                    icon={<ExperimentOutlined />}
                                    style={{ marginTop: 12 }}
                                    disabled={!retrievalQuery.trim()}
                                    onClick={() => setRetrievalRan(true)}
                                >
                                    开始测试
                                </Button>
                                {retrievalRan && (
                                    <div className="peonyai-retrieval-results">
                                        <Flex
                                            align="center"
                                            justify="space-between"
                                        >
                                            <Typography.Title level={5}>
                                                检索结果
                                            </Typography.Title>
                                            <Typography.Text type="secondary">
                                                返回 {RETRIEVAL_RESULTS.length}{" "}
                                                个切片 · 42 ms
                                            </Typography.Text>
                                        </Flex>
                                        <List
                                            dataSource={RETRIEVAL_RESULTS}
                                            renderItem={(result, index) => (
                                                <List.Item key={result.key}>
                                                    <div className="peonyai-retrieval-result">
                                                        <Flex
                                                            align="center"
                                                            gap={8}
                                                            wrap
                                                        >
                                                            <Typography.Text
                                                                strong
                                                            >
                                                                {index + 1}.{" "}
                                                                {result.source}
                                                            </Typography.Text>
                                                            <Tag>
                                                                {result.chunk}
                                                            </Tag>
                                                            <Tag color="green">
                                                                相关度{" "}
                                                                {result.score}%
                                                            </Tag>
                                                        </Flex>
                                                        <Typography.Paragraph>
                                                            {result.content}
                                                        </Typography.Paragraph>
                                                    </div>
                                                </List.Item>
                                            )}
                                        />
                                    </div>
                                )}
                            </section>
                        )}
                    </div>
                </div>
            )}

            <Modal
                title="解析内容"
                open={parsedDocument !== null}
                footer={null}
                width={720}
                onCancel={() => setParsedDocument(null)}
            >
                {parsedDocument && (
                    <div className="peonyai-parsed-document">
                        <Typography.Text strong>
                            {parsedDocument.name}
                        </Typography.Text>
                        <Typography.Paragraph type="secondary">
                            已解析为 48 个文本切片，最近更新于{" "}
                            {parsedDocument.uploadedTime}
                        </Typography.Paragraph>
                        <Typography.Paragraph>
                            Peony AI 为团队提供统一的 Agent
                            创建、配置、发布与使用体验。管理员可以在资源中心维护模型、工具、Skills
                            与知识库，并将可复用资源挂载到 Agent。
                        </Typography.Paragraph>
                        <Typography.Paragraph>
                            文档完成解析和向量化后即可参与检索。内容更新时，系统会重新处理受影响的文本切片，并保留可追踪的来源信息。
                        </Typography.Paragraph>
                    </div>
                )}
            </Modal>

            <Modal
                title="新建知识库"
                open={createOpen}
                okText="创建"
                cancelText="取消"
                onOk={() => void createKnowledgeBase()}
                onCancel={() => {
                    setCreateOpen(false);
                    createForm.resetFields();
                }}
            >
                <Form form={createForm} layout="vertical" requiredMark={false}>
                    <Form.Item
                        name="name"
                        label="名称"
                        rules={[
                            { required: true, message: "请输入知识库名称" },
                            { max: 80, message: "名称不能超过 80 个字符" },
                        ]}
                    >
                        <Input placeholder="例如：产品与服务手册" />
                    </Form.Item>
                    <Form.Item
                        name="description"
                        label="描述"
                        rules={[
                            { required: true, message: "请输入知识库描述" },
                            { max: 240, message: "描述不能超过 240 个字符" },
                        ]}
                    >
                        <Input.TextArea
                            rows={3}
                            showCount
                            maxLength={240}
                            placeholder="说明知识库包含的资料及适用场景"
                        />
                    </Form.Item>
                </Form>
            </Modal>

            <Modal
                title="上传文档"
                open={uploadOpen}
                okText="上传并处理"
                cancelText="取消"
                okButtonProps={{ disabled: !uploadSelected }}
                onOk={addDocument}
                onCancel={() => {
                    setUploadOpen(false);
                    setUploadSelected(false);
                }}
            >
                <Upload.Dragger
                    accept=".pdf,.doc,.docx,.md,.txt"
                    maxCount={1}
                    beforeUpload={() => {
                        setUploadSelected(true);
                        return false;
                    }}
                    onRemove={() => {
                        setUploadSelected(false);
                    }}
                >
                    <p className="ant-upload-drag-icon">
                        <InboxOutlined />
                    </p>
                    <p className="ant-upload-text">点击或拖拽文档到此处</p>
                    <p className="ant-upload-hint">
                        支持 PDF、Word、Markdown
                        和纯文本，上传成功后依次完成解析和向量化
                    </p>
                </Upload.Dragger>
            </Modal>
        </>
    );
}
