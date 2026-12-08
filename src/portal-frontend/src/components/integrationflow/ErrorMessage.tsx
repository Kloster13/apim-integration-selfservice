type ErrorMessageProps = {
  message: string | null;
};

const ErrorMessage = ({ message }: ErrorMessageProps) => {
  if (!message) return null;
  return <p style={{ color: "red" }}>{message}</p>;
};

export default ErrorMessage;
