#pragma warning disable EF1001
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace OpenGauss.EntityFrameworkCore.Query
{
    internal sealed class OpenGaussJsonCollectionTableExpression : TableValuedFunctionExpression
    {
        private readonly IReadOnlyList<(string Name, string StoreType)> _columns;
        private readonly string _elementType;

        public OpenGaussJsonCollectionTableExpression(
            string alias,
            SqlExpression jsonExpression,
            IReadOnlyList<(string Name, string StoreType)> columns,
            string storeType)
            : base(alias, storeType == "json" ? "json_array_elements" : "jsonb_array_elements", null, true, [jsonExpression])
        {
            _columns = columns;
            _elementType = storeType == "json" ? "json" : "jsonb";
        }

        public IReadOnlyList<(string Name, string StoreType)> Columns => _columns;

        public string ElementType => _elementType;

        protected override Expression VisitChildren(ExpressionVisitor visitor)
        {
            var arguments = Arguments.Select(argument => (SqlExpression)visitor.Visit(argument)).ToArray();
            return arguments.SequenceEqual(Arguments)
                ? this
                : new OpenGaussJsonCollectionTableExpression(Alias, arguments[0], _columns, _elementType);
        }

        public override TableExpressionBase Clone(string? alias, ExpressionVisitor cloningExpressionVisitor)
        {
            var clonedArguments = Arguments.Select(argument => (SqlExpression)cloningExpressionVisitor.Visit(argument)).ToArray();
            return new OpenGaussJsonCollectionTableExpression(alias ?? Alias, clonedArguments[0], _columns, _elementType);
        }

        public override TableValuedFunctionExpression WithAlias(string newAlias)
            => new OpenGaussJsonCollectionTableExpression(newAlias, Arguments[0], _columns, _elementType);

        public override Expression Quote()
            => throw new NotSupportedException("Quoting an openGauss JSON collection table expression is not supported.");

        protected override void Print(ExpressionPrinter expressionPrinter)
        {
            expressionPrinter.Append("json_array_elements(");
            expressionPrinter.Visit(Arguments[0]);
            expressionPrinter.Append($") AS {Alias}");
        }
    }
}
#pragma warning restore EF1001
