# OpenGaussConnector ADO.NET Issues for the EF Core Provider

Status date: 2026-12-22. Reference connector: published `OpenGaussConnector` 0.2.0
(`cocosip/opengauss-connector-dotnet`).
The provider calls connector public APIs; none of the EF Core provider sources
need to change to work around an unfixed connector issue in this document.
The provider adopted the published `OpenGaussConnector` `0.2.0` on `efcore/10.0`
on 2026-12-22 and now pins the exact dependency `[0.2.0]`. The EF8 and
EF9 branches are not created yet; when created they start from this `0.2.0` baseline.

## Bottom line for EF Core development

The original review contained two false blockers and several overstated claims.
After re-checking the connector source and running live probes/tests on openGauss
7.0.0 in PG (`appdb`), A (`appdb_a`) and B (`appdb_b`):

- **CONN-ISSUE-01 to 04, 06 and 07 were real connector defects/gaps and are fixed
  in the 0.2.0 connector release.** The provider can continue development without
  waiting for connector changes.
- **CONN-ISSUE-05 was not a missing public API.** `AddTypeResolverFactory` is a
  public `IOpenGaussTypeMapper` member and the factory/resolver/handler base types
  are public (they live under `.Internal.TypeHandling`, so their stability is not
  promised). Shipping extension packages already use this surface.
- **CONN-ISSUE-08 was not a connector blocker.** Public array parameters and
  `DataTypeName = "integer[]"` were already supported and live-tested. Native array
  support in EF Core is a provider-side deferred feature, not a connector defect.
- **CONN-ISSUE-09 is a new live defect in 0.2.0.** Multi-table nested-loop/cross-join
  queries in PG mode can return corrupted integer and long result columns; see the
  reproduction below. It is a Connector defect, not a provider SQL defect.

The EF Core provider can continue implementing and testing these areas now:

1. Scalar mappings and parameter configuration, including explicit type names
   with modifiers such as `character varying(100)`, `numeric(10,2)` and
   `timestamp(3) with time zone`.
2. Standard unsigned CLR values through `DbType.SByte`, `UInt16`, `UInt32` and
   `UInt64`; connector mappings are now cross-mode safe. Provider converters can
   remain or be simplified later.
3. Native arrays and `EF.Parameter(array)` on the provider side. Connector accepts
   `OpenGaussDbType.Array | element` and element type names; no new connector
   contract is required.
4. B-mode extension types (`uint1/2/4/8`, `year`, `varbinary/binary`, blob types):
   public enum values and type-name mappings now exist, and explicit enum/DTO
   roundtrips pass live in B mode.
5. Reverse engineering and identity handling. Connector now reports identity
   columns through both `GetColumnSchema()`/`GetSchemaTable()` and
   `GetSchema("Columns")`; the provider may keep or later replace its catalog SQL.
6. B-mode savepoints. Connector quotes savepoint names with mode-aware syntax.
7. Custom provider extensions may use the existing public resolver-factory API,
   accepting that its namespace is currently `Internal`; no public-API wait is
   required for development.

## Corrected issue status

| ID | Original claim | Verified conclusion | Connector state (0.2.0, 2026-12-21) |
| --- | --- | --- | --- |
| CONN-ISSUE-01 | Fixed-length `DbType` maps to `Text`; explicit type modifiers do not resolve | Confirmed: both were real | Fixed: fixed-length `DbType` maps to `char`; built-in type names are parsed for aliases, numeric modifiers, time-zone modifiers and array suffixes. Protocol limit: Parse/Bind carries parameter OIDs, not typmods, so exact `(n)/(p,s)` enforcement still depends on column context or SQL casts. |
| CONN-ISSUE-02 | `DataTypeName` loses to prior `DbType`, getters disagree, null handler dereferences | Core precedence/getter defect confirmed; null-handler dereference claim was false | Fixed: `DataTypeName`, `DbType` and `OpenGaussDbType` are mutually consistent on assignment; getters reflect built-in mappings (unknown custom names report `Object`/`Unknown`); unknown/invalid names throw `NotSupportedException`. |
| CONN-ISSUE-03 | B-mode types are in resolver but not public enum/type table | Confirmed as public-surface gap, not missing handlers | Fixed: public enum members and bidirectional type-name/display mappings added. B-only types are explicit (`OpenGaussDbType.UInt1`, `DataTypeName="uint1"`, etc.); standard CLR/DbType mappings remain cross-mode types rather than auto-selecting B-only types. |
| CONN-ISSUE-04 | Unsigned `DbType` setters throw and `ushort` value inference fails | Confirmed behavior; design gap | Fixed: `SByte -> smallint`, `UInt16 -> integer`, `UInt32 -> bigint`, `UInt64 -> numeric(20,0)`; CLR inference and roundtrips (including maxima) are covered. |
| CONN-ISSUE-05 | No public custom type-handler registration | **Not correct as written.** The registration API is public; types are under `Internal` namespaces and lack a stability promise | No connector blocker. Optional API governance/documentation task only. |
| CONN-ISSUE-06 | `server_version` 9.2.4 hides features; identity metadata incomplete | Partly confirmed. `server_version` remains 9.2.4 and identity was missing from `GetColumnSchema`/`GetSchemaTable`; product version/compatibility mode are public (`OpenGaussVersion`, `CompatibilityMode`, `LongServerVersion`) | Identity fixed in column schema: `IsIdentity` and `IsAutoIncrement` now report openGauss identity columns in PG/A/B; `GetSchema("Columns")` was already available. |
| CONN-ISSUE-07 | B-mode savepoint quoting always uses double quotes | Confirmed live: `SAVEPOINT "a;b"` fails in B mode; PG/A are fine | Fixed: mode-aware quoting uses backticks in B and double quotes otherwise; live special-name savepoint tests pass in PG/A/B. openGauss 7.0.0 B mode itself rejects doubled-backtick identifiers, so names containing a backtick are rejected by the connector with a clear `NotSupportedException` instead of sending invalid SQL. |
| CONN-ISSUE-08 | No DataTypeName array resolution; EF cannot send array through ADO contract | **Not correct as connector blocker.** `DataTypeName="integer[]"`, `OpenGaussDbType.Array | element` and CLR array inference were already supported and tested | No connector fix required. EF native arrays/`EF.Parameter(array)` remain a provider-side feature scope decision. |
| CONN-ISSUE-09 | Integer/long result columns are corrupted for multi-table nested-loop/cross joins in PG mode | Confirmed live on openGauss 7.0.0 with `OpenGaussConnector` 0.2.0 using only public `OpenGaussConnection`/`OpenGaussCommand` APIs; casting the same columns to text returns the correct values | Open; connector/server boundary fix required. The provider's official query-spec run skips the four affected `OperatorsQueryTests` scenarios and does not work around Connector internals. |

## Key evidence and boundaries

### CONN-ISSUE-01: fixed-length types and explicit modifiers

- `DbType.StringFixedLength` and `DbType.AnsiStringFixedLength` now map to
  `OpenGaussDbType.Char`; `OpenGaussDbType.Char` displays as `character`.
- Explicit names are normalized before handler lookup: common aliases
  (`int4`, `varchar`, `timestamptz`, `bpchar`, etc.), whitespace/case, numeric
  modifiers such as `numeric(10,2)`, time-zone forms such as
  `timestamp(3) with time zone`, and array suffixes such as `varchar(10)[]`.
- PostgreSQL's extended-query Parse message specifies parameter type OIDs; Bind
  supplies values, not type typmods. Therefore `character(5)` selects the
  `character` handler and binds the value, but enforcing/preserving exact length
  semantics still requires the target column or an explicit server cast. Tests
  assert the selected server base type, not that the wire protocol carries `(5)`.
- Invalid modifiers or unknown names now fail with `NotSupportedException`
  rather than a null handler dereference.

### CONN-ISSUE-02: parameter precedence

- Setting `DataTypeName` clears a previously set `DbType`/`OpenGaussDbType`;
  setting either `DbType` or `OpenGaussDbType` clears an explicit `DataTypeName`.
  Setting a value does not override an explicit type.
- `DbType`/`OpenGaussDbType`/`DataTypeName` getters now agree for built-in names;
  unknown custom names report `DbType.Object` and `OpenGaussDbType.Unknown`.
- Assignment-order and unknown/invalid-name tests cover both non-generic and
  normal execution paths.

### CONN-ISSUE-03 and CONN-ISSUE-04: B-mode and unsigned types

- New public enum values: `UInt1`, `UInt2`, `UInt4`, `UInt8`, `Year`, `Varbinary`,
  `Binary`, `TinyBlob`, `MediumBlob`, `LongBlob`, with matching DataTypeName and
  DbType display mappings.
- Standard unsigned mappings are deliberately cross-mode safe; they do not
  silently select B-only types. B-mode-only types are selected explicitly by
  public enum or `DataTypeName`.
- Note for provider mapping code: default EF integer mapping is
  `sbyte/byte/short -> smallint`, `ushort/int -> integer`,
  `uint/long -> bigint`, and `ulong -> numeric(20,0)`. Existing provider
  converters are compatible and no longer necessary for connector support.

### CONN-ISSUE-05: extension registration is public

`IOpenGaussTypeMapper.AddTypeResolverFactory` is public, and
`TypeHandlerResolverFactory`, `TypeHandlerResolver`, `TypeMappingInfo`,
`OpenGaussTypeHandler` and `PhysicalConnector` are public. They sit in
`Internal` namespaces. `OpenGaussConnector.NodaTime`, Json.NET, GeoJSON and
NetTopologySuite packages already implement/use this surface. Treat it as a
public-but-unstable extension point, not as an unavailable API.

### CONN-ISSUE-06: version and identity metadata

- `PostgreSqlVersion`/`ServerVersion` still reflect the server's reported
  `9.2.4`; the connector does not rewrite server-reported compatibility versions.
- `OpenGaussVersion` (parsed from `SELECT version()`), `LongServerVersion` and
  `CompatibilityMode` are public. Provider code should use these rather than
  making openGauss feature decisions from `PostgreSqlVersion`.
- Identity detection now uses the column's `information_schema.columns.is_identity`
  value for openGauss and PostgreSQL 10+, sets `IsIdentity`, and treats identity
  columns as auto-increment. `GetSchema("Columns")` already exposed the identity
  metadata columns.

### CONN-ISSUE-07: savepoint quoting

- `Save`, `Rollback` and `Release` now share a mode-aware quoting helper:
  backticks in B mode, double quotes otherwise.
- Live tests cover names needing quoting (`a;b`, `MixedCase`, spaces, quotes) in
  PG, A and B. An embedded backtick in a B-mode savepoint name is rejected by
  the live openGauss 7.0.0 server even with MySQL doubled-backtick quoting
  (verified directly with server-side `gsql` as well); the connector now raises
  a clear `NotSupportedException` before sending. PG/A still accept such names.

### CONN-ISSUE-08: arrays are available

- `OpenGaussDbType.Array | elementType`, CLR array/list inference, and
  `DataTypeName = "integer[]"`/`"varchar(10)[]"` are public and live-tested.
- `System.Data.DbType` has no element-typed array value, so absence of a
  `DbType`-to-array mapping is inherent to ADO.NET, not a connector omission.
- The provider now maps simple one-dimensional primitive array properties and
  query parameters (`integer[]`, `text[]`, `uuid[]`) with explicit `T[]`
  `DataTypeName`, generates array DDL, and translates `EF.Parameter(array)` and
  array-column `Contains` through `unnest(...)` in offline SQL tests across
  PG/A/B/C/D. Live array round trips now pass in all five modes through the
  feature probe and official query-spec families; nested or multi-dimensional
  arrays remain deferred.

### CONN-ISSUE-09: multi-table nested-loop/cross-join integer decoding

Confirmed live on openGauss 7.0.0 (PG mode) with published `OpenGaussConnector` 0.2.0
through only public connector APIs. With tables `t1(id integer, value text)` and
`t2(id integer, value integer)` containing ids `1,2,3`, this query returns corrupted
`Int32` values:

```sql
SELECT o.id AS id1, o0.id AS id2
FROM t1 AS o CROSS JOIN t2 AS o0
```

The connector returns `Int32: 822083584` for id `1` (`0x31000000`),
`Int32: 838860800` for id `2` (`0x32000000`) and `Int32: 855638016` for id `3`
(`0x33000000`); the same values appear for `JOIN ... ON true` and for multi-table
`FROM` lists. `SELECT o.id::text, o0.id::text ...` returns the correct `"1"`, `"2"`,
`"3"`, and adding `WHERE o.id = o0.id` returns the correct integers, so the stored
data and provider SQL are correct. The provider's official `OperatorsQueryTests`
self-join/cross-join scenarios are therefore skipped with this reason; the provider
does not bypass the Connector boundary. The Connector needs to fix result-column
decoding for this plan shape.

## Provider-side follow-up matrix

| Connector area | Provider impact now | Follow-up |
| --- | --- | --- |
| Fixed-length and explicit modifiers | No need to avoid `DataTypeName`; explicit names with modifiers now resolve | Decide whether to use fixed-length `DbType` or explicit type names; add live tests for typmod/enforcement and do not claim wire typmod transport |
| Unsigned types | Connector supports standard unsigned DbType/CLR inference | Optionally simplify provider converters; keep full-range tests |
| B-mode types | Public enum and DataTypeName paths available | Add mappings only if B-mode extension types enter provider scope |
| IDENTITY metadata | `GetColumnSchema`/`GetSchemaTable` now report identity/autoincrement | Optionally use connector metadata or keep catalog SQL; add reverse-engineering tests |
| B-mode savepoints | Connector fixed | Add provider B-mode transaction/savepoint live test if savepoints are in scope |
| Array / `EF.Parameter(array)` | Connector supports arrays; provider maps simple primitive array columns/parameters and emits `unnest(...)` with explicit `T[]` `DataTypeName` metadata | Add live DDL/CRUD/query result/error tests; keep nested/multi-dimensional arrays deferred |
| Custom handlers | Public but `Internal` namespace | Use existing extension factory with stability caveat, or wait for namespace/API stabilization |

## Verification performed

Connector 0.2.0 release candidate verified on 2026-12-21 against openGauss 7.0.0
(`appdb` PG, `appdb_a` A, `appdb_b` B), .NET SDK 10.0.403:

- Targeted connector regression tests covering all fixes: PG 22 passed / 1
  expected PG-only skip, A 22 passed / 1 expected skip, B 23 passed / 0 skipped.
- Full connector core suite on PG (net8.0, net9.0 and net10.0, privileged
  test user): 3046 passed / 324 skipped / 0 failed on each runtime; full A core
  on net10.0: 3042 passed / 328 skipped / 0 failed; B focused fixtures: 13
  passed / 3 skipped / 0 failed.
- Offline connector suite: 864 passed / 0 failed across net8.0/net9.0/net10.0.
  Plain `dotnet test OpenGaussConnector.slnx` with no live connection also
  passes in Debug and Release with 864 offline cases and no live attempts.
  The full solution builds with 0 warnings / 0 errors across all target
  frameworks; package verification passed for all seven 0.2.0 packages with
  five assets each.
- Detailed connector evidence is recorded in the connector repository
  (`docs/opengauss-connector-progress.md`).
- EF Core provider sources were not modified by this connector review.
