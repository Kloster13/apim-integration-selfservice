type TextAnswerProps = {
  value: string;
  type?: "text" | "url";
  onChange: (value: string) => void;
};

const TextAnswer = ({ value, type = "text", onChange }: TextAnswerProps) => {
  return (
    <input
      className="form-control"
      type={type}
      value={value}
      onChange={(e) => onChange(e.target.value)}
    />
  );
};

export default TextAnswer;
