import { useEffect, useState } from "react";
import { useNavigate, useLocation } from "react-router-dom";
import { api } from "../../../lib/api";
import { useAuth } from "../../../lib/auth";

interface UserProfile {
  userId: string;
  email: string;
  userName: string;
  emailConfirmed: boolean;
  phoneNumber: string | null;
  phoneNumberConfirmed: boolean;
  twoFactorEnabled: boolean;
  roles: string[];
  firstName?: string;
  lastName?: string;
  profilePictureUrl?: string;
}

export function ProfilePage() {
  const navigate = useNavigate();
  const location = useLocation();
  const { isAuthenticated, logout, refreshProfile, loading: authLoading } = useAuth();

  const [profile, setProfile] = useState<UserProfile | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [successMsg, setSuccessMsg] = useState(location.state?.message || "");

  // Edit profile state
  const [editing, setEditing] = useState(false);
  const [editForm, setEditForm] = useState({
    userName: "",
    phoneNumber: "",
    firstName: "",
    lastName: "",
  });
  const [editLoading, setEditLoading] = useState(false);
  const [editError, setEditError] = useState("");

  // Change password state
  const [changingPassword, setChangingPassword] = useState(false);
  const [passwordForm, setPasswordForm] = useState({
    currentPassword: "",
    newPassword: "",
    confirmNewPassword: "",
  });
  const [passwordLoading, setPasswordLoading] = useState(false);
  const [passwordError, setPasswordError] = useState("");

  useEffect(() => {
    // Wait for auth to finish initializing before checking authentication
    if (authLoading) return;

    if (!isAuthenticated) {
      navigate("/login");
      return;
    }
    loadProfile();
  }, [authLoading, isAuthenticated, navigate]);

  const loadProfile = () => {
    setLoading(true);
    api
      .get("/api/v1/users/me")
      .then((response) => {
        setProfile(response.data);
        setEditForm({
          userName: response.data.userName,
          phoneNumber: response.data.phoneNumber || "",
          firstName: response.data.firstName || "",
          lastName: response.data.lastName || "",
        });
        setLoading(false);
      })
      .catch((err) => {
        if (err.response?.status === 401) {
          navigate("/login");
        } else {
          setError(err.response?.data?.message || "Error al cargar el perfil");
          setLoading(false);
        }
      });
  };

  const handleEditSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setEditError("");
    setEditLoading(true);

    try {
      const response = await api.put("/api/v1/users/me", {
        userName: editForm.userName,
        phoneNumber: editForm.phoneNumber || null,
        firstName: editForm.firstName || null,
        lastName: editForm.lastName || null,
      });
      setProfile((prev) =>
        prev
          ? {
              ...prev,
              userName: response.data.userName ?? editForm.userName,
              phoneNumber: response.data.phoneNumber ?? editForm.phoneNumber,
              firstName: editForm.firstName || prev.firstName,
              lastName: editForm.lastName || prev.lastName,
            }
          : prev
      );
      setEditing(false);
      setSuccessMsg("Perfil actualizado correctamente.");
      refreshProfile();
      setTimeout(() => setSuccessMsg(""), 3000);
    } catch (err: unknown) {
      const axiosErr = err as { response?: { data?: { detail?: string; title?: string } } };
      setEditError(axiosErr.response?.data?.detail || axiosErr.response?.data?.title || "Error al actualizar el perfil");
    } finally {
      setEditLoading(false);
    }
  };

  const handlePasswordSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setPasswordError("");

    if (passwordForm.newPassword !== passwordForm.confirmNewPassword) {
      setPasswordError("Las contrasenas no coinciden.");
      return;
    }

    if (passwordForm.newPassword.length < 8) {
      setPasswordError("La nueva contrasena debe tener al menos 8 caracteres.");
      return;
    }

    setPasswordLoading(true);

    try {
      await api.post("/api/v1/users/me/password", {
        currentPassword: passwordForm.currentPassword,
        newPassword: passwordForm.newPassword,
        confirmNewPassword: passwordForm.confirmNewPassword,
      });
      setChangingPassword(false);
      setPasswordForm({ currentPassword: "", newPassword: "", confirmNewPassword: "" });
      setSuccessMsg("Contrasena cambiada correctamente.");
      setTimeout(() => setSuccessMsg(""), 3000);
    } catch (err: unknown) {
      const axiosErr = err as { response?: { data?: { detail?: string; title?: string }; status?: number } };
      if (axiosErr.response?.status === 401) {
        setPasswordError("La contrasena actual es incorrecta.");
      } else {
        setPasswordError(
          axiosErr.response?.data?.detail || axiosErr.response?.data?.title || "Error al cambiar la contrasena"
        );
      }
    } finally {
      setPasswordLoading(false);
    }
  };

  const handleLogout = () => {
    logout();
    navigate("/login");
  };

  // While auth is still initializing, show a neutral spinner
  if (authLoading || loading) {
    return (
      <div className="flex justify-center items-center min-h-[400px]">
        <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-primary-600"></div>
      </div>
    );
  }

  if (error) {
    return (
      <div className="max-w-4xl mx-auto mt-8">
        <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded">{error}</div>
      </div>
    );
  }

  if (!profile) return null;

  const displayName =
    profile.firstName || profile.lastName
      ? [profile.firstName, profile.lastName].filter(Boolean).join(" ")
      : profile.userName;

  const isGoogleUser = !!profile.profilePictureUrl;

  return (
    <div className="max-w-4xl mx-auto mt-8">
      {successMsg && (
        <div className="bg-green-50 border border-green-200 text-green-700 px-4 py-3 rounded-lg mb-4 flex items-center gap-2">
          <svg className="w-5 h-5 flex-shrink-0" fill="currentColor" viewBox="0 0 20 20">
            <path fillRule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zm3.707-9.293a1 1 0 00-1.414-1.414L9 10.586 7.707 9.293a1 1 0 00-1.414 1.414l2 2a1 1 0 001.414 0l4-4z" clipRule="evenodd" />
          </svg>
          {successMsg}
        </div>
      )}

      <div className="bg-white shadow-md rounded-lg overflow-hidden">
        <div className="bg-gradient-to-r from-blue-500 to-blue-600 px-6 py-8">
          <div className="flex items-center gap-4">
            {/* Avatar: Google photo or default icon */}
            {isGoogleUser ? (
              <img
                src={profile.profilePictureUrl}
                alt={displayName}
                className="w-20 h-20 rounded-full border-4 border-white/30 object-cover"
                referrerPolicy="no-referrer"
              />
            ) : (
              <div className="bg-white/20 backdrop-blur-sm p-4 rounded-full">
                <svg className="w-10 h-10 text-white" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M16 7a4 4 0 11-8 0 4 4 0 018 0zM12 14a7 7 0 00-7 7h14a7 7 0 00-7-7z" />
                </svg>
              </div>
            )}
            <div>
              <h1 className="text-3xl font-bold text-white">{displayName}</h1>
              <p className="text-blue-100 mt-1">{profile.email}</p>
              {isGoogleUser && (
                <span className="inline-flex items-center gap-1 mt-1 px-2 py-0.5 rounded-full text-xs font-medium bg-white/20 text-white">
                  <svg className="w-3.5 h-3.5" viewBox="0 0 24 24" fill="currentColor">
                    <path d="M22.56 12.25c0-.78-.07-1.53-.2-2.25H12v4.26h5.92c-.26 1.37-1.04 2.53-2.21 3.31v2.77h3.57c2.08-1.92 3.28-4.74 3.28-8.09z" />
                    <path d="M12 23c2.97 0 5.46-.98 7.28-2.66l-3.57-2.77c-.98.66-2.23 1.06-3.71 1.06-2.86 0-5.29-1.93-6.16-4.53H2.18v2.84C3.99 20.53 7.7 23 12 23z" />
                    <path d="M5.84 14.09c-.22-.66-.35-1.36-.35-2.09s.13-1.43.35-2.09V7.07H2.18C1.43 8.55 1 10.22 1 12s.43 3.45 1.18 4.93l2.85-2.22.81-.62z" />
                    <path d="M12 5.38c1.62 0 3.06.56 4.21 1.64l3.15-3.15C17.45 2.09 14.97 1 12 1 7.7 1 3.99 3.47 2.18 7.07l3.66 2.84c.87-2.6 3.3-4.53 6.16-4.53z" />
                  </svg>
                  Cuenta de Google
                </span>
              )}
            </div>
          </div>
        </div>

        <div className="p-6">
          {/* Profile Info (view mode) */}
          {!editing && (
            <div className="space-y-6">
              <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
                {(profile.firstName || profile.lastName) && (
                  <>
                    <div>
                      <label className="block text-sm font-medium text-gray-700 mb-2">Nombre</label>
                      <span className="text-gray-900">{profile.firstName || "—"}</span>
                    </div>
                    <div>
                      <label className="block text-sm font-medium text-gray-700 mb-2">Apellido</label>
                      <span className="text-gray-900">{profile.lastName || "—"}</span>
                    </div>
                  </>
                )}

                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-2">Email</label>
                  <div className="flex items-center gap-2">
                    <span className="text-gray-900">{profile.email}</span>
                    {profile.emailConfirmed ? (
                      <span className="inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-green-100 text-green-800">
                        Verificado
                      </span>
                    ) : (
                      <span className="inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-yellow-100 text-yellow-800">
                        No verificado
                      </span>
                    )}
                  </div>
                </div>

                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-2">Nombre de Usuario</label>
                  <span className="text-gray-900">{profile.userName}</span>
                </div>

                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-2">Telefono</label>
                  <span className="text-gray-900">{profile.phoneNumber || "No especificado"}</span>
                </div>

                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-2">Roles</label>
                  <div className="flex gap-2">
                    {profile.roles.map((role) => (
                      <span
                        key={role}
                        className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium ${
                          role === "Admin" ? "bg-purple-100 text-purple-800" : "bg-blue-100 text-blue-800"
                        }`}
                      >
                        {role}
                      </span>
                    ))}
                  </div>
                </div>

                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-2">ID de Usuario</label>
                  <span className="text-gray-500 text-sm font-mono">{profile.userId}</span>
                </div>
              </div>
            </div>
          )}

          {/* Edit Profile Form */}
          {editing && (
            <form onSubmit={handleEditSubmit} className="space-y-4">
              <h3 className="text-lg font-semibold text-gray-900 mb-4">Editar Perfil</h3>

              {editError && (
                <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded-lg text-sm">
                  {editError}
                </div>
              )}

              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <div>
                  <label htmlFor="firstName" className="block text-sm font-medium text-gray-700 mb-1">
                    Nombre
                  </label>
                  <input
                    type="text"
                    id="firstName"
                    value={editForm.firstName}
                    onChange={(e) => setEditForm({ ...editForm, firstName: e.target.value })}
                    className="w-full px-3 py-2 border border-gray-300 rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                    placeholder="Tu nombre"
                  />
                </div>

                <div>
                  <label htmlFor="lastName" className="block text-sm font-medium text-gray-700 mb-1">
                    Apellido
                  </label>
                  <input
                    type="text"
                    id="lastName"
                    value={editForm.lastName}
                    onChange={(e) => setEditForm({ ...editForm, lastName: e.target.value })}
                    className="w-full px-3 py-2 border border-gray-300 rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                    placeholder="Tu apellido"
                  />
                </div>
              </div>

              <div>
                <label htmlFor="userName" className="block text-sm font-medium text-gray-700 mb-1">
                  Nombre de Usuario
                </label>
                <input
                  type="text"
                  id="userName"
                  value={editForm.userName}
                  onChange={(e) => setEditForm({ ...editForm, userName: e.target.value })}
                  required
                  className="w-full px-3 py-2 border border-gray-300 rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                />
              </div>

              <div>
                <label htmlFor="phoneNumber" className="block text-sm font-medium text-gray-700 mb-1">
                  Telefono
                </label>
                <input
                  type="tel"
                  id="phoneNumber"
                  value={editForm.phoneNumber}
                  onChange={(e) => setEditForm({ ...editForm, phoneNumber: e.target.value })}
                  className="w-full px-3 py-2 border border-gray-300 rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                  placeholder="+54 11 1234-5678"
                />
              </div>

              <div className="flex gap-3 pt-2">
                <button
                  type="submit"
                  disabled={editLoading}
                  className="bg-blue-600 hover:bg-blue-700 text-white font-medium py-2 px-4 rounded-md transition disabled:opacity-50"
                >
                  {editLoading ? "Guardando..." : "Guardar Cambios"}
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setEditing(false);
                    setEditError("");
                    setEditForm({
                      userName: profile.userName,
                      phoneNumber: profile.phoneNumber || "",
                      firstName: profile.firstName || "",
                      lastName: profile.lastName || "",
                    });
                  }}
                  className="bg-gray-100 hover:bg-gray-200 text-gray-700 font-medium py-2 px-4 rounded-md transition"
                >
                  Cancelar
                </button>
              </div>
            </form>
          )}

          {/* Change Password Form — hidden for Google-only accounts */}
          {changingPassword && (
            <form onSubmit={handlePasswordSubmit} className="mt-6 pt-6 border-t border-gray-200 space-y-4">
              <h3 className="text-lg font-semibold text-gray-900 mb-4">Cambiar Contrasena</h3>

              {passwordError && (
                <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded-lg text-sm">
                  {passwordError}
                </div>
              )}

              <div>
                <label htmlFor="currentPassword" className="block text-sm font-medium text-gray-700 mb-1">
                  Contrasena Actual
                </label>
                <input
                  type="password"
                  id="currentPassword"
                  value={passwordForm.currentPassword}
                  onChange={(e) => setPasswordForm({ ...passwordForm, currentPassword: e.target.value })}
                  required
                  className="w-full px-3 py-2 border border-gray-300 rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                />
              </div>

              <div>
                <label htmlFor="newPassword" className="block text-sm font-medium text-gray-700 mb-1">
                  Nueva Contrasena
                </label>
                <input
                  type="password"
                  id="newPassword"
                  value={passwordForm.newPassword}
                  onChange={(e) => setPasswordForm({ ...passwordForm, newPassword: e.target.value })}
                  required
                  minLength={8}
                  className="w-full px-3 py-2 border border-gray-300 rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                />
                <p className="mt-1 text-xs text-gray-500">
                  Minimo 8 caracteres, mayusculas, minusculas, numero y caracter especial.
                </p>
              </div>

              <div>
                <label htmlFor="confirmNewPassword" className="block text-sm font-medium text-gray-700 mb-1">
                  Confirmar Nueva Contrasena
                </label>
                <input
                  type="password"
                  id="confirmNewPassword"
                  value={passwordForm.confirmNewPassword}
                  onChange={(e) => setPasswordForm({ ...passwordForm, confirmNewPassword: e.target.value })}
                  required
                  minLength={8}
                  className="w-full px-3 py-2 border border-gray-300 rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                />
              </div>

              <div className="flex gap-3 pt-2">
                <button
                  type="submit"
                  disabled={passwordLoading}
                  className="bg-blue-600 hover:bg-blue-700 text-white font-medium py-2 px-4 rounded-md transition disabled:opacity-50"
                >
                  {passwordLoading ? "Cambiando..." : "Cambiar Contrasena"}
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setChangingPassword(false);
                    setPasswordError("");
                    setPasswordForm({ currentPassword: "", newPassword: "", confirmNewPassword: "" });
                  }}
                  className="bg-gray-100 hover:bg-gray-200 text-gray-700 font-medium py-2 px-4 rounded-md transition"
                >
                  Cancelar
                </button>
              </div>
            </form>
          )}

          {/* Action Buttons */}
          <div className="border-t border-gray-200 pt-6 mt-6">
            <div className="flex flex-wrap gap-4">
              {!editing && (
                <button
                  onClick={() => setEditing(true)}
                  className="bg-blue-600 hover:bg-blue-700 text-white font-medium py-2 px-4 rounded-md transition"
                >
                  Editar Perfil
                </button>
              )}
              {!changingPassword && !isGoogleUser && (
                <button
                  onClick={() => setChangingPassword(true)}
                  className="bg-gray-100 hover:bg-gray-200 text-gray-700 font-medium py-2 px-4 rounded-md transition"
                >
                  Cambiar Contrasena
                </button>
              )}
              <button
                onClick={handleLogout}
                className="ml-auto bg-red-50 hover:bg-red-100 text-red-700 font-medium py-2 px-4 rounded-md transition"
              >
                Cerrar Sesion
              </button>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
