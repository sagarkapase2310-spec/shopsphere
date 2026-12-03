import { useState } from 'react';
import type { FormEvent } from 'react';
import { addAddress } from '../../api/addressApi';
import type { Address } from '../../types/order';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Input from '../../components/Input';
import ErrorMessage from '../../components/ErrorMessage';

interface AddressFormProps {
  onSaved: (address: Address) => void; // called after the address is saved
  onCancel: () => void;
}

// A small form to add a new address.
function AddressForm({ onSaved, onCancel }: AddressFormProps) {
  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [line1, setLine1] = useState('');
  const [line2, setLine2] = useState('');
  const [city, setCity] = useState('');
  const [state, setState] = useState('');
  const [postalCode, setPostalCode] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError('');
    setSaving(true);

    try {
      const saved = await addAddress({
        fullName,
        phone,
        line1,
        line2: line2 === '' ? null : line2,
        city,
        state,
        postalCode,
        isDefault: false,
      });
      onSaved(saved);
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  return (
    <form className="card form-card" onSubmit={handleSubmit}>
      <h3>New address</h3>

      {error && <ErrorMessage message={error} />}

      <Input label="Full name" name="fullName" value={fullName} onChange={(e) => setFullName(e.target.value)} required />
      <Input label="Phone (10 digits)" name="phone" value={phone} onChange={(e) => setPhone(e.target.value)} required />
      <Input label="Address line 1" name="line1" value={line1} onChange={(e) => setLine1(e.target.value)} required />
      <Input label="Address line 2 (optional)" name="line2" value={line2} onChange={(e) => setLine2(e.target.value)} />
      <Input label="City" name="city" value={city} onChange={(e) => setCity(e.target.value)} required />
      <Input label="State" name="state" value={state} onChange={(e) => setState(e.target.value)} required />
      <Input label="PIN code (6 digits)" name="postalCode" value={postalCode} onChange={(e) => setPostalCode(e.target.value)} required />

      <div className="button-row">
        <Button type="submit" disabled={saving}>{saving ? 'Saving...' : 'Save address'}</Button>
        <Button type="button" variant="secondary" onClick={onCancel}>Cancel</Button>
      </div>
    </form>
  );
}

export default AddressForm;
