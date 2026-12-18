import { KeyRound, RefreshCw } from 'lucide-react';
import { useEffect, useState } from 'react';
import { isApiError } from '../../api/errors';
import { useCreateUser, useResetPassword, useUpdateUser, useUsers } from '../../api/queries/admin';
import { useLocations } from '../../api/queries/locations';
import { useRooms } from '../../api/queries/rooms';
import type { User, UserRole } from '../../api/types';
import { useAuth } from '../../auth/useAuth';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { FormDialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { MultiSelect } from '../../components/ui/MultiSelect';
import { Pagination } from '../../components/ui/Pagination';
import { Select } from '../../components/ui/Select';
import { applyClientTable, nextSort, sortProps } from '../../lib/clientTable';
import { formatStamp } from '../../lib/time';
import { useUrlState } from '../../lib/useUrlState';
import { RowButton, TableToolbar } from '../master-data/TableToolbar';
import { USER_TABLE_DEFAULTS } from '../master-data/tableDefaults';
import { checkPassword, generatePassword } from './password';

const ROLE_LABEL: Record<UserRole, string> = {
  Administrator: 'Administrator',
  RegionalManager: 'Regional manager',
  RoomOperator: 'Room operator',
};
const ROLES = Object.keys(ROLE_LABEL) as UserRole[];

/**
 * /admin/users. Passwords are typed (or generated) only in the create and reset dialogs; they are sent to
 * the API and then forgotten: no list, toast or later screen shows them, and the API never returns one.
 */
export function UsersTab() {
  const { user: me } = useAuth();
  const users = useUsers();
  const zone = useLocations().data?.[0]?.timeZone ?? 'UTC';
  const [url, set] = useUrlState(USER_TABLE_DEFAULTS);
  const [dialog, setDialog] = useState<{ kind: 'create' } | { kind: 'edit' | 'password'; user: User } | null>(
    null,
  );

  const table = applyClientTable(
    users.data,
    url,
    (u) => `${u.username} ${u.displayName} ${ROLE_LABEL[u.role]}`,
    (u, key) => (key === 'role' ? ROLE_LABEL[u.role] : key === 'name' ? u.displayName : u.username),
  );

  const columns: Column<User>[] = [
    {
      key: 'username',
      header: 'User',
      sortValue: 'username',
      cell: (u) => (
        <span>
          <span className="font-semibold">{u.username}</span>
          {u.id === me?.id && <Badge className="ml-2">You</Badge>}
          <span className="block text-xs text-muted">{u.displayName}</span>
        </span>
      ),
    },
    { key: 'role', header: 'Role', sortValue: 'role', cell: (u) => ROLE_LABEL[u.role] },
    {
      key: 'rooms',
      header: 'Rooms',
      cell: (u) =>
        u.role !== 'RoomOperator' ? (
          <span className="text-xs text-muted">All rooms</span>
        ) : u.assignedRooms.length === 0 ? (
          <span className="text-xs text-warning">None assigned</span>
        ) : (
          <span className="text-xs">{u.assignedRooms.map((r) => r.code).join(', ')}</span>
        ),
    },
    {
      key: 'status',
      header: 'Status',
      cell: (u) => (u.isActive ? <Badge tone="ok">Active</Badge> : <Badge tone="stale">Deactivated</Badge>),
    },
    {
      key: 'created',
      header: 'Created',
      cell: (u) => <span className="num text-xs">{formatStamp(u.createdAtUtc, zone)}</span>,
    },
    {
      key: 'actions',
      header: 'Actions',
      cell: (u) => (
        <div className="flex flex-wrap">
          <RowButton label={`Edit ${u.username}`} onClick={() => setDialog({ kind: 'edit', user: u })}>
            Edit
          </RowButton>
          <RowButton
            label={`Reset password of ${u.username}`}
            onClick={() => setDialog({ kind: 'password', user: u })}
          >
            Reset password
          </RowButton>
        </div>
      ),
    },
  ];

  return (
    <GlassPanel className="p-3">
      <TableToolbar
        searchLabel="Search users"
        q={url.q}
        onSearch={(q) => set({ q, page: '1' }, { replace: true })}
        newLabel="New user"
        onNew={() => setDialog({ kind: 'create' })}
      />
      <DataTable
        caption="Users"
        columns={columns}
        rows={table.rows}
        getRowId={(u) => u.id}
        loading={users.isPending}
        error={users.error}
        onRetry={() => void users.refetch()}
        {...sortProps(url.sort)}
        onSortChange={(key) => set({ sort: nextSort(url.sort, key), page: '1' })}
        empty={<EmptyState title="No user matches" />}
      />
      {table.total > 25 && (
        <Pagination
          className="mt-3"
          page={table.page}
          pageSize={table.pageSize}
          total={table.total}
          onPageChange={(page) => set({ page: String(page) })}
          onPageSizeChange={(size) => set({ pageSize: String(size), page: '1' })}
        />
      )}

      <CreateUserDialog open={dialog?.kind === 'create'} onClose={() => setDialog(null)} />
      {dialog?.kind === 'edit' && (
        <EditUserDialog
          user={dialog.user}
          isSelf={dialog.user.id === me?.id}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog?.kind === 'password' && (
        <ResetPasswordDialog user={dialog.user} onClose={() => setDialog(null)} />
      )}
    </GlassPanel>
  );
}

/** Rooms an operator can be assigned to (active rooms, by code). */
function RoomPicker({
  value,
  onChange,
  error,
}: {
  value: number[];
  onChange: (ids: number[]) => void;
  error?: string;
}) {
  const rooms = useRooms();
  return (
    <div>
      <MultiSelect
        legend="Assigned rooms (the operator sees only these)"
        options={(rooms.data ?? [])
          .filter((r) => r.isActive)
          .map((r) => ({ value: String(r.id), label: r.code }))}
        value={value.map(String)}
        onChange={(ids) => onChange(ids.map(Number))}
      />
      {error && <p className="mt-1 text-sm text-critical">{error}</p>}
    </div>
  );
}

function PasswordField({
  value,
  onChange,
  error,
  label,
}: {
  value: string;
  onChange: (value: string) => void;
  error?: string;
  label: string;
}) {
  const check = checkPassword(value);
  return (
    <div>
      <Field
        label={label}
        type="text"
        autoComplete="new-password"
        spellCheck={false}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        error={error}
        trailing={
          <GlassButton
            iconOnly
            aria-label="Generate a password"
            title="Generate a password"
            icon={<RefreshCw size={16} aria-hidden="true" />}
            onClick={() => onChange(generatePassword())}
          />
        }
      />
      <p className="mt-1 text-xs" aria-live="polite">
        <span className={check.ok ? 'text-ok' : 'text-warning'}>{value ? check.label : 'Required'}</span>
        <span className="text-muted">
          {' '}
          · at least 10 characters with a letter and a digit. Give it to the user now: it is not shown again.
        </span>
      </p>
    </div>
  );
}

type Errors = Record<string, string>;
const firstErrors = (e: unknown): Errors =>
  isApiError(e) ? Object.fromEntries(Object.entries(e.fieldErrors).map(([k, v]) => [k, v[0] ?? ''])) : {};

function CreateUserDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const mutation = useCreateUser();
  const [username, setUsername] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [role, setRole] = useState<UserRole>('RoomOperator');
  const [password, setPassword] = useState('');
  const [roomIds, setRoomIds] = useState<number[]>([]);
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string>();

  useEffect(() => {
    // Opening (or closing) starts from empty fields, so a typed password never lingers in memory.
    setUsername('');
    setDisplayName('');
    setRole('RoomOperator');
    setPassword('');
    setRoomIds([]);
    setErrors({});
    setFormError(undefined);
  }, [open]);

  return (
    <FormDialog
      open={open}
      title="New user"
      submitLabel="Create user"
      busy={mutation.isPending}
      dirty={Boolean(username || displayName || password)}
      onCancel={onClose}
      error={formError}
      wide
      onSubmit={(event) => {
        event.preventDefault();
        const found: Errors = {};
        if (!/^[A-Za-z0-9._-]{3,50}$/.test(username))
          found.username = "3 to 50 letters, digits, '.', '_' or '-'.";
        if (!displayName.trim()) found.displayName = 'Display name is required.';
        if (!checkPassword(password).ok) found.password = 'At least 10 characters with a letter and a digit.';
        setErrors(found);
        if (Object.keys(found).length > 0) return;
        mutation.mutate(
          {
            username,
            displayName: displayName.trim(),
            role,
            password,
            roomIds: role === 'RoomOperator' ? roomIds : [],
          },
          {
            onSuccess: onClose,
            onError: (e) => {
              setErrors(firstErrors(e));
              if (Object.keys(firstErrors(e)).length === 0)
                setFormError(isApiError(e) ? e.userMessage : 'Could not create the user.');
            },
          },
        );
      }}
    >
      <div className="grid gap-3 sm:grid-cols-2">
        <Field
          label="Username"
          autoComplete="off"
          value={username}
          onChange={(e) => setUsername(e.target.value)}
          error={errors.username}
        />
        <Field
          label="Display name"
          value={displayName}
          onChange={(e) => setDisplayName(e.target.value)}
          error={errors.displayName}
        />
        <Select
          label="Role"
          value={role}
          options={ROLES.map((r) => ({ value: r, label: ROLE_LABEL[r] }))}
          onChange={(v) => setRole(v as UserRole)}
        />
        <PasswordField
          label="Temporary password"
          value={password}
          onChange={setPassword}
          error={errors.password}
        />
      </div>
      {role === 'RoomOperator' && <RoomPicker value={roomIds} onChange={setRoomIds} error={errors.roomIds} />}
    </FormDialog>
  );
}

function EditUserDialog({ user, isSelf, onClose }: { user: User; isSelf: boolean; onClose: () => void }) {
  const mutation = useUpdateUser(user.id);
  const [displayName, setDisplayName] = useState(user.displayName);
  const [role, setRole] = useState<UserRole>(user.role);
  const [isActive, setIsActive] = useState(user.isActive);
  const [roomIds, setRoomIds] = useState(user.assignedRooms.map((r) => r.id));
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string>();
  const dirty =
    displayName !== user.displayName ||
    role !== user.role ||
    isActive !== user.isActive ||
    roomIds.join() !== user.assignedRooms.map((r) => r.id).join();

  return (
    <FormDialog
      open
      title={`Edit ${user.username}`}
      description={
        isSelf
          ? 'This is you: you cannot deactivate yourself or remove your own Administrator role.'
          : undefined
      }
      submitLabel="Save user"
      busy={mutation.isPending}
      dirty={dirty}
      onCancel={onClose}
      error={formError}
      wide
      onSubmit={(event) => {
        event.preventDefault();
        if (!displayName.trim()) return setErrors({ displayName: 'Display name is required.' });
        mutation.mutate(
          {
            displayName: displayName.trim(),
            role,
            isActive,
            roomIds: role === 'RoomOperator' ? roomIds : [],
          },
          {
            onSuccess: onClose,
            onError: (e) => {
              setErrors(firstErrors(e));
              if (Object.keys(firstErrors(e)).length === 0)
                setFormError(isApiError(e) ? e.userMessage : 'Could not save the user.');
            },
          },
        );
      }}
    >
      <div className="grid gap-3 sm:grid-cols-2">
        <Field
          label="Display name"
          value={displayName}
          onChange={(e) => setDisplayName(e.target.value)}
          error={errors.displayName}
        />
        <Select
          label="Role"
          value={role}
          disabled={isSelf}
          options={ROLES.map((r) => ({ value: r, label: ROLE_LABEL[r] }))}
          onChange={(v) => setRole(v as UserRole)}
        />
      </div>
      {role === 'RoomOperator' && <RoomPicker value={roomIds} onChange={setRoomIds} error={errors.roomIds} />}
      <label className="flex min-h-11 items-center gap-3 text-sm">
        <input
          type="checkbox"
          checked={isActive}
          disabled={isSelf}
          onChange={(e) => setIsActive(e.target.checked)}
          className="h-5 w-5 accent-[#F7C948]"
        />
        Active (a deactivated user cannot log in; a token they already have stays valid until it expires)
      </label>
    </FormDialog>
  );
}

function ResetPasswordDialog({ user, onClose }: { user: User; onClose: () => void }) {
  const mutation = useResetPassword(user.id);
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string>();
  return (
    <FormDialog
      open
      title={`Reset password · ${user.username}`}
      description="The old password stops working at once. Tell the user the new one in person."
      submitLabel="Set password"
      busy={mutation.isPending}
      dirty={password.length > 0}
      onCancel={onClose}
      onSubmit={(event) => {
        event.preventDefault();
        if (!checkPassword(password).ok) return setError('At least 10 characters with a letter and a digit.');
        mutation.mutate(password, {
          onSuccess: onClose,
          onError: (e) =>
            setError(
              isApiError(e) ? (e.fieldErrors['newPassword']?.[0] ?? e.userMessage) : 'Could not reset.',
            ),
        });
      }}
    >
      <PasswordField label="New password" value={password} onChange={setPassword} error={error} />
      <p className="flex items-center gap-2 text-xs text-muted">
        <KeyRound size={14} aria-hidden="true" /> Passwords are stored only as a salted hash.
      </p>
    </FormDialog>
  );
}
