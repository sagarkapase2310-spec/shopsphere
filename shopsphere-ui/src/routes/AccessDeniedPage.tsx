import { Link } from 'react-router-dom';

// Shown when a logged-in user opens a page their role cannot use.
function AccessDeniedPage() {
  return (
    <div>
      <h1>403 - Access denied</h1>
      <p>You do not have permission to open this page.</p>
      <Link to="/">Go to home</Link>
    </div>
  );
}

export default AccessDeniedPage;
