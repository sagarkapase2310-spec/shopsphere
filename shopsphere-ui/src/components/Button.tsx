import type { ButtonHTMLAttributes } from 'react';

// A reusable button.
// variant = "primary" (filled) or "secondary" (outline)
interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary';
}

function Button({ variant = 'primary', className = '', ...rest }: ButtonProps) {
  return <button className={`btn btn-${variant} ${className}`} {...rest} />;
}

export default Button;
