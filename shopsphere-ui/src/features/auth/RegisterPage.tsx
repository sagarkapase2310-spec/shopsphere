import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from './useAuth';
import Button from '../../components/Button';
import Input from '../../components/Input';
import ErrorMessage from '../../components/ErrorMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';

function RegisterPage() {
  const { register } = useAuth();
  const navigate = useNavigate();

  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError('');

    // Simple check on the browser side. The backend checks the password strength.
    if (password !== confirmPassword) {
      setError('Passwords do not match.');
      return;
    }

    setLoading(true);
    try {
      await register({ firstName, lastName, email, password });
      navigate('/', { replace: true });
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="card form-card">
      <h1>Create account</h1>

      {error && <ErrorMessage message={error} />}

      <form onSubmit={handleSubmit}>
        <Input label="First name" name="firstName" value={firstName}
          onChange={(e) => setFirstName(e.target.value)} required />

        <Input label="Last name" name="lastName" value={lastName}
          onChange={(e) => setLastName(e.target.value)} required />

        <Input label="Email" name="email" type="email" value={email}
          onChange={(e) => setEmail(e.target.value)} required />

        <Input label="Password" name="password" type="password" value={password}
          onChange={(e) => setPassword(e.target.value)} required />
        <p className="hint">At least 8 characters, with upper case, lower case, a number and a symbol.</p>

        <Input label="Confirm password" name="confirmPassword" type="password" value={confirmPassword}
          onChange={(e) => setConfirmPassword(e.target.value)} required />

        <Button type="submit" disabled={loading}>{loading ? 'Creating...' : 'Register'}</Button>
      </form>

      <p>Already have an account? <Link to="/login">Login</Link></p>
    </div>
  );
}

export default RegisterPage;
