import { CircleAlert, Info, X } from "lucide-react";
import type { GlobalNotice } from "../stores/app-store";

export function NoticeBar({ notice, closeLabel, onClose }: {
    notice: GlobalNotice;
    closeLabel: string;
    onClose: () => void;
}) {
    const Icon = notice.warning ? CircleAlert : Info;
    return (
        <div className={`notice-bar${notice.warning ? " notice-warning" : ""}`}>
            <div className="notice-message" role="status">
                <Icon size={16} aria-hidden="true" />
                <span>{notice.message}</span>
            </div>
            {(notice.actions?.length || notice.dismissible) ? (
                <div className="notice-actions">
                    {notice.actions?.map((action) => (
                        <button className="btn-secondary" type="button" key={action.label} disabled={action.disabled} onClick={action.onSelect}>
                            {action.label}
                        </button>
                    ))}
                    {notice.dismissible && (
                        <button className="notice-dismiss" type="button" aria-label={closeLabel} title={closeLabel} onClick={onClose}>
                            <X size={16} aria-hidden="true" />
                        </button>
                    )}
                </div>
            ) : null}
        </div>
    );
}
