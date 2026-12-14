using System;
namespace NightWatch.Contracts
{
    /// <summary>Opaque identity of a simulation obligation, allocated by B. The default struct value is invalid.</summary>
    public readonly struct ObligationId : IEquatable<ObligationId>
    {
        /// <summary>Creates a nonblank, case-sensitive identifier.</summary>
        public ObligationId(string value) { Value = ContractCopy.Text(value, nameof(value)); }
        /// <summary>Opaque ordinal value; null only for an invalid default instance.</summary>
        public string Value { get; }
        /// <summary>Whether this identifier was initialized.</summary>
        public bool IsValid => !string.IsNullOrWhiteSpace(Value);
        /// <summary>Compares the ordinal identifier value.</summary>
        public bool Equals(ObligationId other) => StringComparer.Ordinal.Equals(Value, other.Value);
        /// <summary>Compares another boxed identifier.</summary>
        public override bool Equals(object obj) => obj is ObligationId other && Equals(other);
        /// <summary>Returns a hash consistent with ordinal equality.</summary>
        public override int GetHashCode() => Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value);
        /// <summary>Returns the identifier, or empty text for an invalid default.</summary>
        public override string ToString() => Value ?? string.Empty;
        /// <summary>Tests value equality.</summary>
        public static bool operator ==(ObligationId left, ObligationId right) => left.Equals(right);
        /// <summary>Tests value inequality.</summary>
        public static bool operator !=(ObligationId left, ObligationId right) => !left.Equals(right);
    }
}
