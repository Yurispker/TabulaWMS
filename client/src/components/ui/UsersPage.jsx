import React, { useEffect, useMemo, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { apiClient } from "@/lib/api";
import { LoaderCircle, Plus } from "lucide-react";

const PAGE_SIZE_OPTIONS = [10, 25, 50, 100];
const SEARCH_DEBOUNCE_MS = 300;

export function UsersPage({ user, onCreateUser, onEditUser, onDeleted }) {
  const [users, setUsers] = useState([]);
  const [searchInput, setSearchInput] = useState("");
  const [searchTerm, setSearchTerm] = useState("");
  const [isSearchPending, setIsSearchPending] = useState(false);
  const [pageNumber, setPageNumber] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [isLoading, setIsLoading] = useState(true);
  const [hasLoadedUsers, setHasLoadedUsers] = useState(false);
  const [errorMessage, setErrorMessage] = useState("");
  const [deleteErrorMessage, setDeleteErrorMessage] = useState("");
  const [deletingUserId, setDeletingUserId] = useState("");
  const searchTermRef = useRef(searchTerm);

  useEffect(() => {
    const nextTerm = searchInput.trim();
    const timeoutId = setTimeout(() => {
      if (nextTerm === searchTermRef.current) {
        setIsSearchPending(false);
        return;
      }

      searchTermRef.current = nextTerm;
      setSearchTerm(nextTerm);
      setIsSearchPending(false);
    }, SEARCH_DEBOUNCE_MS);

    return () => clearTimeout(timeoutId);
  }, [searchInput]);

  useEffect(() => {
    if (!user?.token) {
      setErrorMessage("Your session token is missing. Please sign in again.");
      setIsLoading(false);
      setIsSearchPending(false);
      return;
    }

    const controller = new AbortController();

    const loadUsers = async () => {
      setIsLoading(true);
      setErrorMessage("");

      try {
        const response = await apiClient.get("/api/v1/users", {
          headers: { Authorization: `Bearer ${user.token}` },
          signal: controller.signal,
        });

        if (!Array.isArray(response.data)) {
          throw new Error("The server returned an invalid users response.");
        }

        setUsers(response.data);
      } catch (error) {
        if (controller.signal.aborted) return;

        const responseData = error.response?.data;
        const responseMessage =
          typeof responseData === "string"
            ? responseData
            : responseData?.message || responseData?.error;

        if (error.response?.status === 401) {
          setErrorMessage("Your session has expired. Please sign in again.");
        } else if (error.response?.status === 403) {
          setErrorMessage(responseMessage || "You do not have permission to view users.");
        } else if (responseMessage) {
          setErrorMessage(responseMessage);
        } else if (error.request) {
          setErrorMessage("Could not reach the server while loading users.");
        } else {
          setErrorMessage(error.message || "Could not load users.");
        }
      } finally {
        if (!controller.signal.aborted) {
          setIsLoading(false);
          setHasLoadedUsers(true);
        }
      }
    };

    loadUsers();
    return () => controller.abort();
  }, [user?.token]);

  const filteredUsers = useMemo(() => {
    const normalizedSearchTerm = searchTerm.toLowerCase();
    if (!normalizedSearchTerm) return users;

    return users.filter((listedUser) =>
      [listedUser.name, listedUser.email, listedUser.role]
        .some((value) => value?.toLowerCase().includes(normalizedSearchTerm))
    );
  }, [searchTerm, users]);

  const startIndex = (pageNumber - 1) * pageSize;
  const visibleUsers = filteredUsers.slice(startIndex, startIndex + pageSize);

  const handleDeleteUser = async (listedUser) => {
    if (!user?.token) {
      setDeleteErrorMessage("Your session token is missing. Please sign in again.");
      return;
    }

    const confirmed = window.confirm(
      `Are you sure you want to delete user ${listedUser.name || listedUser.email}?`
    );
    if (!confirmed) return;

    setDeletingUserId(listedUser.id);
    setDeleteErrorMessage("");

    try {
      await apiClient.delete(`/api/v1/users/${encodeURIComponent(listedUser.id)}`, {
        headers: { Authorization: `Bearer ${user.token}` },
      });

      setUsers((currentUsers) =>
        currentUsers.filter((currentUser) => currentUser.id !== listedUser.id)
      );
      if (visibleUsers.length === 1 && pageNumber > 1) {
        setPageNumber((currentPage) => currentPage - 1);
      }
      onDeleted(listedUser.name || listedUser.email);
    } catch (error) {
      const responseData = error.response?.data;
      const responseMessage =
        typeof responseData === "string"
          ? responseData
          : responseData?.message || responseData?.error || responseData?.Error;

      if (error.response?.status === 401) {
        setDeleteErrorMessage("Your session has expired. Please sign in again.");
      } else if (error.response?.status === 403) {
        setDeleteErrorMessage(responseMessage || "You do not have permission to delete this user.");
      } else if (error.response?.status === 404) {
        setDeleteErrorMessage("This user no longer exists.");
        setUsers((currentUsers) =>
          currentUsers.filter((currentUser) => currentUser.id !== listedUser.id)
        );
        if (visibleUsers.length === 1 && pageNumber > 1) {
          setPageNumber((currentPage) => currentPage - 1);
        }
      } else if (responseMessage) {
        setDeleteErrorMessage(responseMessage);
      } else if (error.request) {
        setDeleteErrorMessage("Could not reach the server while deleting the user.");
      } else {
        setDeleteErrorMessage(error.message || "Could not delete the user.");
      }
    } finally {
      setDeletingUserId("");
    }
  };

  return (
    <>
      <Button
        type="button"
        className="mb-4"
        onClick={onCreateUser}
        disabled={Boolean(deletingUserId) || isLoading}
      >
        <Plus className="size-4" aria-hidden="true" />
        Create new user
      </Button>

      <section className="rounded-xl border border-border bg-card p-4 shadow-xs md:p-6">
        <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <h2 className="text-xl font-medium">Users</h2>
          <div className="relative w-full sm:w-64">
            <input
              type="search"
              aria-label="Search users"
              placeholder="Search users"
              value={searchInput}
              onChange={(event) => {
                setIsSearchPending(true);
                setSearchInput(event.target.value);
                setPageNumber(1);
              }}
              className="h-9 w-full rounded-lg border border-input bg-background px-3 pr-10 text-foreground placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none"
            />
            {(isSearchPending || isLoading) && (
              <span
                role="status"
                aria-label="Loading users"
                className="absolute top-1/2 right-3 -translate-y-1/2 text-muted-foreground"
              >
                <LoaderCircle className="size-4 animate-spin" aria-hidden="true" />
              </span>
            )}
          </div>
        </div>

        {errorMessage ? (
          <p role="alert" className="mb-3 text-sm text-destructive">
            {errorMessage}
          </p>
        ) : null}
        {deleteErrorMessage ? (
          <p role="alert" className="mb-3 text-sm text-destructive">
            {deleteErrorMessage}
          </p>
        ) : null}

        <div className="overflow-x-auto">
          <table
            aria-busy={isLoading}
            className="w-full min-w-160 text-left text-sm"
          >
            <thead>
              <tr className="border-b border-border text-muted-foreground">
                <th scope="col" className="px-3 py-2 font-medium">Name</th>
                <th scope="col" className="px-3 py-2 font-medium">Email</th>
                <th scope="col" className="px-3 py-2 font-medium">Role</th>
                <th scope="col" className="px-3 py-2 text-right font-medium">Actions</th>
              </tr>
            </thead>
            <tbody>
              {isLoading && !hasLoadedUsers ? (
                Array.from({ length: 5 }, (_, index) => (
                  <tr
                    key={`user-skeleton-${index}`}
                    aria-hidden="true"
                    className="border-b border-border"
                  >
                    <td className="px-3 py-3">
                      <div className="h-4 w-32 animate-pulse rounded bg-muted" />
                    </td>
                    <td className="px-3 py-3">
                      <div className="h-4 w-48 animate-pulse rounded bg-muted" />
                    </td>
                    <td className="px-3 py-3">
                      <div className="h-4 w-20 animate-pulse rounded bg-muted" />
                    </td>
                    <td className="px-3 py-3">
                      <div className="ml-auto h-8 w-24 animate-pulse rounded bg-muted" />
                    </td>
                  </tr>
                ))
              ) : errorMessage ? (
                <tr>
                  <td colSpan={4} role="alert" className="px-3 py-8 text-center text-destructive">
                    {errorMessage}
                  </td>
                </tr>
              ) : visibleUsers.length === 0 ? (
                <tr>
                  <td colSpan={4} className="px-3 py-8 text-center text-muted-foreground">
                    No users found.
                  </td>
                </tr>
              ) : (
                visibleUsers.map((listedUser) => (
                  <tr
                    key={listedUser.id}
                    className="border-b border-border even:[&>td]:bg-muted/50 last:border-0"
                  >
                    <td className="px-3 py-3 font-medium">{listedUser.name}</td>
                    <td className="px-3 py-3">{listedUser.email}</td>
                    <td className="px-3 py-3">{listedUser.role}</td>
                    <td className="px-3 py-3 text-right">
                      <div className="flex justify-end gap-2">
                        <Button
                          type="button"
                          disabled={Boolean(deletingUserId) || isLoading}
                          onClick={() => onEditUser(listedUser)}
                        >
                          Edit
                        </Button>
                        <Button
                          type="button"
                          variant="destructive"
                          disabled={Boolean(deletingUserId) || isLoading}
                          onClick={() => handleDeleteUser(listedUser)}
                        >
                          {deletingUserId === listedUser.id ? "Deleting..." : "Delete"}
                        </Button>
                      </div>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>

        <div className="mt-4 flex flex-col gap-3 border-t border-border pt-4 sm:flex-row sm:items-center sm:justify-between">
          <label className="flex items-center gap-2 text-sm text-muted-foreground">
            Users per page
            <select
              value={pageSize}
              disabled={Boolean(deletingUserId)}
              onChange={(event) => {
                setPageSize(Number(event.target.value));
                setPageNumber(1);
              }}
              className="h-9 rounded-lg border border-input bg-background px-2 text-foreground focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 focus-visible:outline-none"
            >
              {PAGE_SIZE_OPTIONS.map((size) => (
                <option key={size} value={size}>{size}</option>
              ))}
            </select>
          </label>

          <div className="flex items-center justify-between gap-3 text-sm sm:justify-end">
            <span className="text-muted-foreground">
              {filteredUsers.length === 0
                ? "0 users"
                : `${startIndex + 1}–${Math.min(startIndex + pageSize, filteredUsers.length)} of ${filteredUsers.length}`}
            </span>
            <div className="flex gap-2">
              <Button
                type="button"
                variant="outline"
                disabled={pageNumber <= 1 || isLoading || Boolean(deletingUserId)}
                onClick={() => setPageNumber((current) => current - 1)}
              >
                Previous
              </Button>
              <Button
                type="button"
                variant="outline"
                disabled={
                  pageNumber >= Math.ceil(filteredUsers.length / pageSize) ||
                  isLoading ||
                  Boolean(deletingUserId) ||
                  Boolean(errorMessage)
                }
                onClick={() => setPageNumber((current) => current + 1)}
              >
                Next
              </Button>
            </div>
          </div>
        </div>
      </section>
    </>
  );
}
