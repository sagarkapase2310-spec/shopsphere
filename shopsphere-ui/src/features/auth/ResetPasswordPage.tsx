import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { resetPassword } from '../../api/authApi';
import Button from '../../components/Button';
import Input from '../../components/Input';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';

// Opened from the email link: /reset-password?email=...&token=...
function ResetPasswordPage() {
  const [searchParams] = useSearchParams();
  const email = searchParams.get('email') ?? '';
  const token = searchParams.get('token') ?? '';

  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError('');

    if (newPassword !== confirmPassword) {
      setError('Passwords do not match.');
      return;
    }

    setLoading(true);
    try {
      const result = await resetPassword({ email, token, newPassword });
      setMessage(result);
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  if (!email || !token) {
    return (
      <div className="card form-card">
        <ErrorMessage message="This reset link is not valid." />
        <Link to="/forgot-password">Ask for a new link</Link>
      </div>
    );
  }

  return (
    <div className="card form-card">
      <h1>Reset password</h1>
      <p>Account: {email}</p>

      {error && <ErrorMessage message={error} />}

      {message ? (
        <>
          <SuccessMessage message={message} />
          <Link to="/login">Go to login</Link>
        </>
      ) : (
        <form onSubmit={handleSubmit}>
          <Input label="New password" name="newPassword" type="password" value={newPassword}
            onChange={(e) => setNewPassword(e.target.value)} required />

          <Input label="Confirm new password" name="confirmPassword" type="password" value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)} required />

          <Button type="submit" disabled={loading}>{loading ? 'Saving...' : 'Reset password'}</Button>
        </form>
      )}
    </div>
  );
}

export default ResetPasswordPage;
