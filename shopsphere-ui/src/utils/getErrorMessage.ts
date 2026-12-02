import axios from 'axios';

// Turns any API error into one readable sentence for the screen.
// Our API sends errors in these shapes:
//   { message: "...", errors: ["...", "..."] }          (our controllers)
//   { title: "...", errors: { Email: ["..."] } }        (automatic [ApiController] validation)
export function getErrorMessage(error: unknown): string {
  if (!axios.isAxiosError(error)) {
    return 'Something went wrong.';
  }

  if (!error.response) {
    return 'Could not reach the server. Is the API running?';
  }

  const data = error.response.data;

  if (data?.errors) {
    // errors is a list
    if (Array.isArray(data.errors)) {
      return data.errors.join(' ');
    }

    // errors is an object: { FieldName: ["message"] }
    const messages = Object.values(data.errors as Record<string, string[]>).flat();
    if (messages.length > 0) {
      return messages.join(' ');
    }
  }

  if (data?.message) {
    return data.message;
  }

  if (data?.title) {
    return data.title;
  }

  if (error.response.status === 403) {
    return 'You do not have permission to do this.';
  }

  return 'Something went wrong.';
}
