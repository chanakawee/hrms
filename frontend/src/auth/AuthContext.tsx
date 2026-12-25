import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api, setUnauthorizedHandler, tokenStore, type LoginResponse, type User } from '../api/client';

interface AuthState {
    user: User | null;
    loading: boolean;
    login: (email: string, password: string) => Promise<void>;
    logout: () => void
}

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { childern: ReactNode }) {
    const [user, setUser] = useState<User | null>(null);
    const [loading, setLoading] = useState(() => !!tokenStore.get());

    const logout = useCallback(() => {
        tokenStore.clear();
        setUser(null);
    }, []);
    useEffect(() => setUnauthorizedHandler(logout), [logout]);
    useEffect(() => {
        if (!tokenStore.get()) return;
        api<User>('/auth/me').then(setUser).catch(() => tokenStore.clear()).finally(() => setLoading(false));
    }, []);

    const login = useCallback(async (email: string, password: string) =>{
        const res = await api<LoginResponse>('/auth/login', {method: 'POST', json: {email, password}});
        tokenStore.set(res.token);
        setUser(res.user);
    }, []);

    const value = useMemo(()=> ({user, loading, login, logout}), [user, loading, login, logout]);
    return <AuthContext.Provider value = {value}>{children}</AuthContext.Provider>;

}

export function useAuth(): AuthState{
    const ctx = useContext(AuthContext);
    if(!ctx) throw new Error('useAuth muct be used inside AuthProvider');
    return ctx;
}