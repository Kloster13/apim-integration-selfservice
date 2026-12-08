type TextAnswerProps = {
  value: string;
  onChange: (value: string) => void;
};

const TextAnswer = ({ value, onChange }: TextAnswerProps) => {
  return (
    <input
      className="form-control"
      value={value}
      onChange={(e) => onChange(e.target.value)}
    />
  );
};

export default TextAnswer;
