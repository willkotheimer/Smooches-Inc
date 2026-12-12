import Button from '../ui/Button';
import { signIn } from '../auth/session';

/** Signed-out screen. Entra's hosted page handles email, one-time code and sign-up. */
export default function Auth() {
  return (
    <div className="flex flex-col items-center gap-3 py-8 text-center">
      <p className="text-muted">Sign in to get started</p>
      <Button onClick={() => signIn()}>
        <i className="fa-solid fa-right-to-bracket" aria-hidden /> Sign in
      </Button>
      <p className="max-w-xs text-xs text-muted">
        New here? The same button creates your account with just your email.
      </p>
    </div>
  );
}
