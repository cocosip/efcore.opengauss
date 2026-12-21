# OpenGaussConnector ADO.NET Issues for the EF Core Provider

Status date: 2026-12-21. Reference connector: `OpenGaussConnector` 0.1.0
(`src/OpenGaussConnector` in `cocosip/opengauss-connector-dotnet`). The provider
calls only public connector APIs; none of the connector sources were modified by
this repository. The findings below are drive-level gaps or behavior that the EF
Core 10 provider cannot fix without either changing connector code or relying on
internal APIs (which the provider does not do).

## Summary

| ID | Severity for EF provider | State | Impact | Required owner/fix |
| --- | --- | --- | --- | --- |
| CONN-ISSUE-01 | Medium | Confirmed by source/probe | Fixed-length `DbType` values are sent as `Text`, and `DataTypeName` modifiers are not resolved | Connector: map fixed-length types and normalize explicit type names |
| CONN-ISSUE-02 | High if both properties are set | Confirmed by source/probe | `DataTypeName` loses to a previously set `DbType`/`OpenGaussDbType`; `DbType` ignores `DataTypeName`; typed names such as `character varying(100)` or `timestamp(3) with time zone` resolve to no handler | Connector: make explicit `DataTypeName` authoritative and parse modifiers |
| CONN-ISSUE-03 | Medium for B-mode extensions | Confirmed by source | B-mode handler resolver knows `uint1/2/4/8`, `year`, `varbinary/bin`, blob types, but the public enum/type-name table does not expose them | Connector: expose public enum/type mappings and conversions, or document unsupported |
| CONN-ISSUE-04 | Low (provider works around it) | Confirmed by source/probe | Public `DbType.SByte/UInt16/UInt32/UInt64` setters throw `NotSupportedException` | Connector decision; provider already uses signed/numeric mappings and converters |
| CONN-ISSUE-05 | Later extension scope | Confirmed by source/reference docs | Custom type-handler registration is internal-only, so EF cannot support connector extension types safely | Connector: publish supported type-handler registration API |
| CONN-ISSUE-06 | Medium for reverse engineering | Known connector/openGauss limitation | `server_version` reports 9.2.4 and identity metadata is incomplete; serial/nextval recognition needs catalog/default inspection | Connector: expose resolved capability/identity metadata (or document GetSchema limits); provider currently inspects ordinary public catalog SQL |
| CONN-ISSUE-07 | To verify live | Open | Savepoint/identifier quoting in the connector always uses double quotes when quoting is required; B-mode quoting contract must be confirmed before claiming arbitrary savepoint names | Connector/EF live test in B mode; EF-generated savepoint names are simple identifiers |
| CONN-ISSUE-08 | Medium for primitive collections / native arrays | Confirmed by source | Connector has internal array handlers and a provider-specific `OpenGaussDbType.Array` flag, but no `DbType`/`DataTypeName` array mapping and no explicit array-name resolution; EF10 `EF.Parameter(int[])` cannot be sent as one array parameter through the provider-neutral ADO contract | Connector: define public typed array parameter/type-name contract; provider then supports native arrays and `EF.Parameter` |

## CONN-ISSUE-01: Fixed-length DbType and explicit type-name precision

**Observations**

- `src/OpenGaussConnector/TypeMapping/GlobalTypeMapper.cs`, `DbTypeToOpenGaussDbType`:
  `DbType.AnsiStringFixedLength` and `DbType.StringFixedLength` both map to
  `OpenGaussDbType.Text`. `DbType.String` and `DbType.AnsiString` also map to
  `Text`. No `Varchar`/`Char` mapping is selected for finite-size or fixed-size
  strings.
- The same table maps `DbType.StringFixedLength` parameters to the text type
  handler, so parameter `Size` is not enough to select the `character(n)` or
  `character varying(n)` handler.
- `OpenGaussParameter.DataTypeName` can express `"character"` or
  `"character varying"` without a modifier, but `BuiltInTypeHandlerResolver.ResolveByDataTypeName`
  matches exact strings only; it does not strip `(n)`, `(p)`, `(p,s)`, or array
  suffixes. An explicit typed name with a modifier returns no handler.

**Probe (public API only, connector 0.1.0)**

```
new OpenGaussParameter("@p", DbType.StringFixedLength)
    -> OpenGaussDbType=Text, DataTypeName=text, DbType=String
```

**Impact on this provider**

- DDL is generated correctly as `character(n)`/`character varying(n)`.
- Parameter creation uses `DbType.String` plus `Size`, and the server normally
  coerces text to the target column. That is not equivalent to binding a
  `character(n)` parameter for every comparison/cast, and fixed-length trailing
  space/NULL behavior must be verified in each openGauss compatibility mode.
- The provider cannot fix this through `DataTypeName` alone because of
  CONN-ISSUE-02 and the exact-name resolver gap.

**Suggested connector fix**

1. Map `DbType.StringFixedLength` and `DbType.AnsiStringFixedLength` to
   `OpenGaussDbType.Char` (and `DbType.AnsiString`/`String` with a bounded size to
   `Varchar` if the ADO contract is intended to preserve size).
2. Parse explicit type names into base name + typmod: strip
   whitespace/case-insensitive `(p[,s])` and array modifiers before handler lookup;
   retain the original name for the wire parameter type OID/typmod where supported.
3. Add connector unit tests for `DbType.StringFixedLength`, `DbType.AnsiStringFixedLength`,
   `DataTypeName = "character varying(100)"`, `"character(5)"`, `"numeric(10,2)"`,
   `"timestamp(3) with time zone"`, and invalid/unknown names (clear
   `NotSupportedException`, never null-handler dereference).

## CONN-ISSUE-02: `DataTypeName` precedence and unresolved modifiers

**Observations**

- `OpenGaussParameter.ResolveHandler` chooses in this order:
  `_opengaussDbType`, then `_dataTypeName`, then value inference. Setting
  `DataTypeName` after `DbType` clears the cached `Handler` but leaves
  `_opengaussDbType`, so the explicit name is ignored.
- `OpenGaussParameter.DbType` returns the type inferred from `_opengaussDbType`
  or `_value`; it does not consult `_dataTypeName`.
- Setting `DataTypeName` to a typed name with modifiers can yield a null handler
  from `ResolveByDataTypeName`; `OpenGaussParameter.ResolveHandler` does not
  validate that result before `Bind` dereferences `Handler`.

**Probes (public API only, connector 0.1.0)**

```
new OpenGaussParameter("@p", 42) { DataTypeName = "text" }
    -> DbType=Int32 (inferred from value), DataTypeName=text

new OpenGaussParameter("@p", 42) { DbType = DbType.Int32, DataTypeName = "text" }
    -> DbType=Int32, OpenGaussDbType=Integer, DataTypeName=text
```

Both probes show that `DataTypeName` is not reflected in the ADO `DbType` and
that a prior `DbType` wins handler resolution.

**Provider workaround and remaining risk**

- `OpenGaussScalarTypeMapping.ConfigureParameter` sets `DataTypeName` only for
  mappings whose `DbType` is null (`TimestampTzDate`, `TimestampTzOffset`,
  `Interval`). It does not combine a non-null `DbType` with a conflicting
  `DataTypeName` in a way that changes existing behavior.
- `timestamp with time zone` and `interval` are sent without `(precision)` in the
  explicit name; parameter precision is also set separately. Per-mode binding of
  precision and fixed-length values therefore needs live confirmation after the
  connector fixes explicit type-name handling.

**Suggested connector fix**

1. Define and test precedence: setting `DataTypeName` should clear
   `_opengaussDbType`/handler (or handler resolution should prefer explicit
   `DataTypeName`); `DbType`/`OpenGaussDbType` getters should reflect the resolved
   handler or return `DbType.Object` when only a custom type name is known.
2. Normalize type names as in CONN-ISSUE-01 and throw a clear
   `NotSupportedException`/`ArgumentException` when an explicit name has no
   handler instead of allowing a null dereference.
3. Add tests for both assignment orders and null parameter values (`DBNull.Value`)
   with explicit `DataTypeName`, including `timestamp with time zone` and
   `interval`.

## CONN-ISSUE-03: B-mode types are in the resolver but not the public mapping surface

**Observations**

- `src/OpenGaussConnector/TypeMapping/BuiltInTypeHandlerResolver.cs` has explicit
  `ResolveByDataTypeName` branches for openGauss B-mode types:
  `uint1`, `uint2`, `uint4`, `uint8`, `year`, `varbinary`, `binary`, `tinyblob`,
  `mediumblob`, and `longblob`.
- `Types/OpenGaussDbType.cs` has no corresponding public enum members, and
  `GlobalTypeMapper.OpenGaussDbTypeToDataTypeName` does not map them. The
  `DbTypeToOpenGaussDbType` table rejects unsigned `DbType` values.
- As a result, a user can only reach these handlers through an untyped
  `DataTypeName` string (with the limitations in CONN-ISSUE-02); the provider
  cannot declare a typed mapping for them through the public enum.

**Provider decision**

The current EF10 vertical slice intentionally maps only the cross-mode scalar
contract (standard integer signed types, `ulong` as `numeric(20,0)`, standard
text/binary/Guid/temporal types). B-mode unsigned/binary/blob/year types are not
claimed and native arrays remain deferred.

**Suggested connector fix (if B-mode extensions are in scope)**

Add public `OpenGaussDbType` values and bidirectional type-name/`DbType` mappings
for the resolver's B-mode types, document the CLR representation and conversions,
and add connector tests covering parameter write/read and `uint64`/very large
values. Until then, document these types as connector-only.

## CONN-ISSUE-04: Unsigned standard `DbType` setters are rejected

**Observation**

`GlobalTypeMapper.DbTypeToOpenGaussDbType` returns `null` for `DbType.SByte`,
`DbType.UInt16`, `DbType.UInt32`, and `DbType.UInt64`. `OpenGaussParameter.DbType`
then throws `NotSupportedException: The parameter type DbType.UInt16 isn't
supported by PostgreSQL or OpenGauss`. A `ushort` value alone reports
`DbType.Object`.

**Provider workaround**

`OpenGaussTypeMappingSource` maps the CLR unsigned types through checked
converters to signed provider types (`byte`/`sbyte`/`ushort` -> `smallint`,
`uint` -> `integer`, `ulong` -> `numeric(20,0)` with a decimal converter) and
tests those parameter values. This is safe for the supported CLR ranges, but the
connector has no direct ADO.NET unsigned mapping.

**Suggested connector decision**

Either add public unsigned mappings (preferring the existing B-mode `uint1/2/4/8`
handlers where the server mode supports them, with clear cross-mode behavior) or
document the signed/provider-type workaround as the supported ADO contract.

## CONN-ISSUE-05: No public custom type-handler registration

The connector documents a custom type-handler registration surface using
`Internal` namespace types. The provider does not reference internals or use
reflection to reach it. Before EF Core extension types (arrays, JSON/JSONB,
enums/composites, NodaTime, etc.) can be supported, the connector needs a
public, versioned registration surface (or a public provider-facing type-mapping
API). The current provider only maps connector-supported scalars and rejects
unsupported store types.

## CONN-ISSUE-06: Catalog/identity metadata limitations for reverse engineering

- openGauss reports `server_version` 9.2.4, which hides PostgreSQL feature gates;
  the provider never branches on that version.
- `GENERATED ... AS IDENTITY` is accepted by the server but not reliably reported
  as auto-increment in connector metadata; `serial`/`nextval` defaults can be
  recognized.
- `OpenGaussSchema` exposes `is_identity` columns from `GetSchema`, but the
  provider's initial reverse-engineering implementation uses direct public catalog
  SQL (`pg_class`, `pg_attribute`, `pg_attrdef`, `pg_constraint`, `pg_index`,
  `information_schema.sequences`) so it can recognize `nextval` defaults and
  preserve names. It has not been exercised against a live server here.

**Suggested connector improvement**

Publish a supported capability/metadata API for server version/sql_compatibility
and normalized column metadata (including serial/nextval recognition), or
explicitly document the catalog limitations of `GetSchema`. Do not expect EF
providers to use internal connector metadata.

## CONN-ISSUE-07: B-mode savepoint/identifier quoting (live verification item)

`OpenGaussTransaction.Save` quotes a savepoint name with double quotes whenever
`RequiresQuoting(name)` is true. The EF provider's mode contract says B-mode SQL
identifiers use backticks and PG/A/C/D use double quotes. EF-generated savepoint
names use simple identifiers, so the current provider does not depend on quoting
special savepoint names, but direct connector users may. A live B-mode probe
should confirm whether required quoting works or whether the connector must use
mode-aware quoting. This is an open verification item, not a confirmed failure.

## CONN-ISSUE-08: Native array parameter contract is not exposed through standard ADO types

**Observations**

- The connector contains internal `ArrayHandler<TElement>` implementations and
  exposes the `OpenGaussDbType.Array` flag, including a fallback in
  `GlobalTypeMapper.OpenGaussDbTypeToDataTypeName` that appends `"[]"`.
- `GlobalTypeMapper.DbTypeToOpenGaussDbType` has no array mapping, and
  `BuiltInTypeHandlerResolver.ResolveByDataTypeName` has no `integer[]` /
  `text[]` / `varchar[]` parsing; array resolution is only through the
  provider-specific `OpenGaussDbType.Array | elementType` flag.
- EF Core's `RelationalTypeMapping` contract is provider-neutral (`DbType` and
  `DataTypeName` plus parameter configuration); binding an array as one
  parameter would require relying on the provider-specific enum and its array
  element/wire contract, which this provider deliberately keeps out of its
  mapping surface for the first release.

**Impact**

- Default EF10 `Contains` over a collection is supported offline using
  `EF.MultipleParameters`/scalar expansion (`OpenGaussPrimitiveCollectionTypeMapping`).
- `EF.Constant` and `EF.MultipleParameters` are supported and SQL-tested; native
  array collection columns and `EF.Parameter(array)` are deferred. The current
  provider fails those forms with a standard EF translation error rather than
  fabricating array parameters through internals.

**Suggested connector fix**

Expose a public, documented array parameter mapping contract (type name
resolution for `T[]`, element type metadata, nullability/lower-bound handling,
and a `DbType`/public type-mapper route or a public provider-extension hook).
Add connector tests for writing/reading `int[]`, `string[]`, empty arrays,
NULLs, and multi-dimensional arrays on supported openGauss modes. The provider
can then add native array mappings and `EF.Parameter` translation as a
separate tested increment.

## Provider-side follow-up matrix

| Connector issue | Provider code that avoids or exposes it | Follow-up after connector change |
| --- | --- | --- |
| CONN-ISSUE-01 | `Storage/OpenGaussScalarTypeMapping.cs` (`DbType.String` + `Size`) | Send explicit `character(n)`/`varchar(n)` handler; add fixed-length live comparisons |
| CONN-ISSUE-02 | `Storage/OpenGaussScalarTypeMapping.cs` (`DataTypeName` only when `DbType` null) | Set typed names with precision and assert bound parameter metadata |
| CONN-ISSUE-03 | `Storage/OpenGaussTypeMappingSource.cs` (standard scalar contract) | Decide per-mode B extension mappings only with connector public API and live tests |
| CONN-ISSUE-04 | Unsigned converters in `OpenGaussTypeMappingSource.cs` | Simplify only after connector unsigned contract is explicit |
| CONN-ISSUE-05 | `Storage/OpenGaussTypeMappingSource.cs` rejects unsupported store types | Add extension mappings through a public connector API |
| CONN-ISSUE-06 | `Design/OpenGaussDatabaseModelFactory.cs` uses public catalog SQL | Replace/augment with connector metadata only if it remains evidence-backed |
| CONN-ISSUE-07 | EF uses its own simple savepoint names | Add provider live B-mode savepoint test and connector fix if needed |
| CONN-ISSUE-08 | `OpenGaussPrimitiveCollectionTypeMapping` expands query collections to scalar parameters | Add native array/`EF.Parameter` support only after the connector publishes the array contract |
