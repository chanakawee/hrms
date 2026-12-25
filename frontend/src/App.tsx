import type { ReactNode } from "react";
import { Navigate, Route, Routes, useLocation } from "react-router-dom";
import { useAuth } from "./auth/AuthContext";
import Chat from './pages/Chat';
import Login from './pages/Login';

function RequireAuth({children}: {children: ReactNode}){
  const { user, loading} = useAuth();
  const location = useLocation();
  if(loading) return <p>Loading...</p>;
  if(!user) return <Navigate to="/login" replace state={{ from: location.pathname}} />;
  return <>{children}</>;
}

export default function App(){
  return (
    <Routes>
      <Route path="/login" element={<Login />} />
      <Route path="/" element={<RequireAuth><Chat /></RequireAuth>} />"
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}