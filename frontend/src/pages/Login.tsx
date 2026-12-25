import { useState, type FormEvent } from "react";
import { Navigate , useLocation, useNavigate} from "react-router-dom";
import { useAuth } from "../auth/AuthContext";

const demo = [['Employee', 'chanaka@demo.test'], ['Manager','dilini@demo.test'],['HR', 'hr@demo.test']];

export default function Login(){
    const {user, login} = useAuth();
    const navigate = useNavigate();
    const location = useLocation();
    const [email, setEmail] = useState('');
    const [password, setPassword] = useState('');
    const [error, setError] = useState('');
    const [busy, setBusy]  = useState(false);

    const from = (location.state as { from?: string} | null)?.from ?? '/';
    if(user) return <Navigate to = {from} replace />;

    async function submit(e: FormEvent){
        e.preventDefault();
        setError('');
        setBusy(true);
        try{
            await login(email, password);
            navigate(from, {replace: true})
        }catch(err){
            setError((err as Error).message);
        }finally{
            setBusy(false);
        }
    }

    return (
    <form className="card" onSubmit={submit}>
      <h1>Sign in</h1>
      {error && <p className="error-text" role="alert">{error}</p>}
      <input type="email" placeholder="Email" value={email} onChange={(e) => setEmail(e.target.value)} required autoFocus />
      <input type="password" placeholder="Password" value={password} onChange={(e) => setPassword(e.target.value)} required />
      <button disabled={busy}>{busy ? 'Signing in...' : 'Sign in'}</button>
      <p>Demo accounts (password Passw0rd!):</p>
      <div>
        {demo.map(([label, mail]) => (
          <button key={mail} type="button" onClick={() => { setEmail(mail); setPassword('Passw0rd!'); }}>{label}</button>
        ))}
      </div>
    </form>
  );
}