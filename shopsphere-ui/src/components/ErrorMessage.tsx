// Shows an error in a red box.
interface ErrorMessageProps {
  message: string;
}

function ErrorMessage({ message }: ErrorMessageProps) {
  return <div className="error-box">{message}</div>;
}

export default ErrorMessage;
