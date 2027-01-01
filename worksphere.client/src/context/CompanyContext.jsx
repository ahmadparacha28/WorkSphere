import { createContext, useContext, useEffect, useMemo, useState } from "react";
import api from "../services/api";
import { useAuth } from "./AuthContext";

const CompanyContext = createContext(null);

export function CompanyProvider({ children }) {
  const { user } = useAuth();
  const [company, setCompany] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const loadCompany = async () => {
    setLoading(true);
    setError("");
    try {
      const response = await api.get("/settings/company");
      setCompany(response.data);
    } catch (requestError) {
      setError(requestError.response?.data?.message || "Could not load company settings.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    if (user) {
      loadCompany();
    } else {
      setLoading(false);
      setCompany(null);
      setError("");
    }
  }, [user]);

  const refreshCompany = async () => {
    await loadCompany();
  };

  const value = useMemo(
    () => ({ company, loading, error, refreshCompany }),
    [company, loading, error]
  );

  return (
    <CompanyContext.Provider value={value}>
      {children}
    </CompanyContext.Provider>
  );
}

export function useCompany() {
  return useContext(CompanyContext);
}
