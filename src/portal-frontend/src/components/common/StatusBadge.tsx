type StatusBadgeProps = {
  status: string;
};

// The backend sends the enum name. The partner sees plain language.
const STATUS_LABELS: Record<string, string> = {
  Received: "Waiting",
  InProgress: "In progress",
  Completed: "Done",
  Failed: "Failed",
};

const StatusBadge = ({ status }: StatusBadgeProps) => {
  return (
    <span className={`status-badge status-badge--${status.toLowerCase()}`}>
      {STATUS_LABELS[status] ?? status}
    </span>
  );
};

export default StatusBadge;
