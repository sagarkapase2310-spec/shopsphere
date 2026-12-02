import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from './useAuth';
import Button from '../../components/Button';
import Input from '../../components/Input';
import ErrorMessage from '../../components/ErrorMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { STAFF_ROLES } from '../../types/auth';

function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault(); // stop the browser from reloading the page
    setError('');
    setLoading(true);

    try {
      const user = await login({ email, password });

      // Go back to the page the user wanted, or to the right home page for the role.
      const from = (location.state as { from?: string } | null)?.from;
      const isStaff = user.roles.some((role) => STAFF_ROLES.includes(role as never));
      navigate(from ?? (isStaff ? '/admin' : '/'), { replace: true });
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="card form-card">
      <h1>Login</h1>

      {error && <ErrorMessage message={error} />}

      <form onSubmit={handleSubmit}>
        <Input label="Email" name="email" type="email" value={email}
          onChange={(e) => setEmail(e.target.value)} required />

        <Input label="Password" name="password" type="password" value={password}
          onChange={(e) => setPassword(e.target.value)} required />

        <Button type="submit" disabled={loading}>{loading ? 'Logging in...' : 'Login'}</Button>
      </form>

      <p><Link to="/forgot-password">Forgot password?</Link></p>
      <p>New here? <Link to="/register">Create an account</Link></p>
    </div>
  );
}

export default LoginPage;
