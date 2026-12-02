import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { forgotPassword } from '../../api/authApi';
import Button from '../../components/Button';
import Input from '../../components/Input';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';

function ForgotPasswordPage() {
  const [email, setEmail] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError('');
    setMessage('');
    setLoading(true);

    try {
      const result = await forgotPassword(email);
      setMessage(result);
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="card form-card">
      <h1>Forgot password</h1>
      <p className="hint">
        For now no real email is sent. Find the reset link in the API console or in the Logs folder.
      </p>

      {error && <ErrorMessage message={error} />}
      {message && <SuccessMessage message={message} />}

      <form onSubmit={handleSubmit}>
        <Input label="Email" name="email" type="email" value={email}
          onChange={(e) => setEmail(e.target.value)} required />

        <Button type="submit" disabled={loading}>{loading ? 'Sending...' : 'Send reset link'}</Button>
      </form>

      <p><Link to="/login">Back to login</Link></p>
    </div>
  );
}

export default ForgotPasswordPage;
