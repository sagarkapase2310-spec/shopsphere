// Shows a success message in a green box.
interface SuccessMessageProps {
  message: string;
}

function SuccessMessage({ message }: SuccessMessageProps) {
  return <div className="success-box">{message}</div>;
}

export default SuccessMessage;
