type TextAnswerProps = {
  value: string;
  onChange: (value: string) => void;
};

const TextAnswer = ({ value, onChange }: TextAnswerProps) => {
  return <input value={value} onChange={(e) => onChange(e.target.value)} />;
};

export default TextAnswer;
