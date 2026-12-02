import type { InputHTMLAttributes } from 'react';

// A reusable text box with a label and an optional error message.
interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  error?: string;
}

function Input({ label, error, id, ...rest }: InputProps) {
  const inputId = id ?? rest.name;

  return (
    <div className="form-field">
      <label htmlFor={inputId}>{label}</label>
      <input id={inputId} className="input" {...rest} />
      {error && <span className="field-error">{error}</span>}
    </div>
  );
}

export default Input;
