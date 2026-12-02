// Shows a spinning circle while data is loading.
interface LoaderProps {
  text?: string;
}

function Loader({ text = 'Loading...' }: LoaderProps) {
  return (
    <div className="loader">
      <span className="spinner" />
      <span>{text}</span>
    </div>
  );
}

export default Loader;
