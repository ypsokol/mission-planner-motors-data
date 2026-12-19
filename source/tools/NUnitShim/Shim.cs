using System;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class TestFixtureAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
    public sealed class CategoryAttribute : Attribute
    {
        public CategoryAttribute(string name) { Name = name; }
        public string Name { get; private set; }
    }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public static class Assert
    {
        public static void IsTrue(bool condition, string message = null)
        {
            if (!condition) throw new AssertionException("Expected true. " + message);
        }

        public static void IsFalse(bool condition, string message = null)
        {
            if (condition) throw new AssertionException("Expected false. " + message);
        }

        public static void AreEqual(object expected, object actual, string message = null)
        {
            if (!Equals(expected, actual))
                throw new AssertionException("Expected <" + expected + "> but was <" + actual + ">. " + message);
        }

        public static void AreEqual(double expected, double actual, double delta, string message = null)
        {
            if (double.IsNaN(expected) && double.IsNaN(actual)) return;
            if (Math.Abs(expected - actual) > delta)
                throw new AssertionException("Expected " + expected + " +/- " + delta + " but was " + actual + ". " + message);
        }

        public static T Throws<T>(Action action, string message = null) where T : Exception
        {
            try { action(); }
            catch (T ex) { return ex; }
            catch (Exception ex) { throw new AssertionException("Expected " + typeof(T).Name + " but got " + ex.GetType().Name + ". " + message); }
            throw new AssertionException("Expected " + typeof(T).Name + " but nothing was thrown. " + message);
        }
    }
}
