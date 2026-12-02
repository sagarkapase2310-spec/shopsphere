import { Link } from 'react-router-dom';

// Shown when the URL does not match any page.
function NotFoundPage() {
  return (
    <div className="content">
      <h1>404 - Page not found</h1>
      <Link to="/">Go to home</Link>
    </div>
  );
}

export default NotFoundPage;
