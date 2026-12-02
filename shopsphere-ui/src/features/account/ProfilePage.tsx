import { useState } from 'react';
import type { FormEvent } from 'react';
import { useAuth } from '../auth/useAuth';
import { changeMyPassword, updateMyProfile } from '../../api/userApi';
import Button from '../../components/Button';
import Input from '../../components/Input';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';

// "My profile" page: change name / phone, and change password.
function ProfilePage() {
  const { user, updateUser } = useAuth();

  // ----- profile form -----
  const [firstName, setFirstName] = useState(user?.firstName ?? '');
  const [lastName, setLastName] = useState(user?.lastName ?? '');
  const [phoneNumber, setPhoneNumber] = useState(user?.phoneNumber ?? '');
  const [profileMessage, setProfileMessage] = useState('');
  const [profileError, setProfileError] = useState('');

  // ----- password form -----
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [passwordMessage, setPasswordMessage] = useState('');
  const [passwordError, setPasswordError] = useState('');

  async function handleProfileSubmit(event: FormEvent) {
    event.preventDefault();
    setProfileMessage('');
    setProfileError('');

    try {
      const updated = await updateMyProfile({
        firstName,
        lastName,
        phoneNumber: phoneNumber === '' ? null : phoneNumber,
      });
      updateUser(updated);
      setProfileMessage('Profile saved.');
    } catch (err) {
      setProfileError(getErrorMessage(err));
    }
  }

  async function handlePasswordSubmit(event: FormEvent) {
    event.preventDefault();
    setPasswordMessage('');
    setPasswordError('');

    try {
      const result = await changeMyPassword({ currentPassword, newPassword });
      setPasswordMessage(result);
      setCurrentPassword('');
      setNewPassword('');
    } catch (err) {
      setPasswordError(getErrorMessage(err));
    }
  }

  return (
    <div>
      <h1>My profile</h1>
      <p>Email: {user?.email} &nbsp;|&nbsp; Role: {user?.roles.join(', ')}</p>

      <div className="card form-card">
        <h3>Details</h3>
        {profileError && <ErrorMessage message={profileError} />}
        {profileMessage && <SuccessMessage message={profileMessage} />}

        <form onSubmit={handleProfileSubmit}>
          <Input label="First name" name="firstName" value={firstName}
            onChange={(e) => setFirstName(e.target.value)} required />
          <Input label="Last name" name="lastName" value={lastName}
            onChange={(e) => setLastName(e.target.value)} required />
          <Input label="Phone number" name="phoneNumber" value={phoneNumber}
            onChange={(e) => setPhoneNumber(e.target.value)} />
          <Button type="submit">Save</Button>
        </form>
      </div>

      <div className="card form-card">
        <h3>Change password</h3>
        {passwordError && <ErrorMessage message={passwordError} />}
        {passwordMessage && <SuccessMessage message={passwordMessage} />}

        <form onSubmit={handlePasswordSubmit}>
          <Input label="Current password" name="currentPassword" type="password" value={currentPassword}
            onChange={(e) => setCurrentPassword(e.target.value)} required />
          <Input label="New password" name="newPassword" type="password" value={newPassword}
            onChange={(e) => setNewPassword(e.target.value)} required />
          <Button type="submit">Change password</Button>
        </form>
      </div>
    </div>
  );
}

export default ProfilePage;
