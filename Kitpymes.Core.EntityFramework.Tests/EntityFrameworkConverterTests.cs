namespace Kitpymes.Core.EntityFramework.Tests
{
    using Kitpymes.Core.Entities;
    using Kitpymes.Core.Entities.Enumerations;
    using Kitpymes.Core.Entities.ValueObjects;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class EntityFrameworkConverterTests
    {
        [TestMethod]
        public void EnumConvertName()
        {
            var expectedEnum = GenderEnum.Male;
            var expectedEnumName = GenderEnum.Male.Name;

            var convert = EntityFrameworkConverter.ToEnumName<GenderEnum, int>();

            var actualEnum = convert.ConvertFromProvider(expectedEnumName);
            var actualEnumName = convert.ConvertToProvider(expectedEnum);

            Assert.AreEqual(expectedEnum, actualEnum);
            Assert.AreEqual(expectedEnumName, actualEnumName);
        }

        [TestMethod]
        public void EnumConvertValue()
        {
            var expectedEnum = GenderEnum.Male;
            var expectedEnumValue = GenderEnum.Male.Name;

            var convert = EntityFrameworkConverter.ToEnumName<GenderEnum, int>();

            var actualEnum = convert.ConvertFromProvider(expectedEnumValue);
            var actualEnumValue = convert.ConvertToProvider(expectedEnum);

            Assert.AreEqual(expectedEnum, actualEnum);
            Assert.AreEqual(expectedEnumValue, actualEnumValue);
        }

        [TestMethod]
        public void StatusActiveConvert()
        {
            var expectedEnum = StatusEnum.Active;
            var expectedActive = StatusEnum.Active.ToString();

            var convert = EntityFrameworkConverter.ToStatus();

            var actualEnum = convert.ConvertFromProvider(expectedActive);
            var actualActive = convert.ConvertToProvider(expectedEnum);

            Assert.AreEqual(expectedEnum, actualEnum);
            Assert.AreEqual(expectedActive, actualActive);
        }

        [TestMethod]
        public void StatusInactiveConvert()
        {
            var expectedEnum = StatusEnum.Inactive;
            var expectedInactive = StatusEnum.Inactive.ToString();

            var convert = EntityFrameworkConverter.ToStatus();

            var actualEnum = convert.ConvertFromProvider(expectedInactive);
            var actualInactive = convert.ConvertToProvider(expectedEnum);

            Assert.AreEqual(expectedEnum, actualEnum);
            Assert.AreEqual(expectedInactive, actualInactive);
        }

        [TestMethod]
        public void EmailConvert()
        {
            var value = "email@email.com";

            var expectedEnum = Email.Create(value);
            var expectedString = value;

            var convert = EntityFrameworkConverter.ToEmail();

            var actualEnum = convert.ConvertFromProvider(expectedString);
            var actualString = convert.ConvertToProvider(expectedEnum);

            Assert.AreEqual(expectedEnum.ToString(), actualEnum?.ToString());
            Assert.AreEqual(expectedString, actualString);
        }

        [TestMethod]
        public void NameConvert()
        {
            var value = "Juan pedro";

            var expectedEnum = Name.Create(value);
            var expectedString = value;

            var convert = EntityFrameworkConverter.ToName();

            var actualEnum = convert.ConvertFromProvider(expectedString);
            var actualString = convert.ConvertToProvider(expectedEnum);

            Assert.AreEqual(expectedEnum.ToString(), actualEnum?.ToString());
            Assert.AreEqual(expectedString, actualString);
        }

        [TestMethod]
        public void SubdomainConvert()
        {
            var value = "documents"; // Ej. documents.kitpymes.com

            var expectedEnum = Subdomain.Create(value);
            var expectedString = value;

            var convert = EntityFrameworkConverter.ToSubdomain();

            var actualEnum = convert.ConvertFromProvider(expectedString);
            var actualString = convert.ConvertToProvider(expectedEnum);

            Assert.AreEqual(expectedEnum.ToString(), actualEnum?.ToString());
            Assert.AreEqual(expectedString, actualString);
        }

        // Una fila guardada con una regla anterior se lee aunque hoy no se pudiera crear.
        [TestMethod]
        public void Leer_NoValidaNiCambiaLoGuardado()
        {
            Assert.AreEqual("no es un correo", ((Email)EntityFrameworkConverter.ToEmail().ConvertFromProvider("no es un correo")!).Value);
            Assert.AreEqual("N4me!", ((Name)EntityFrameworkConverter.ToName().ConvertFromProvider("N4me!")!).Value);
            Assert.AreEqual("MAYÚSCULAS", ((Subdomain)EntityFrameworkConverter.ToSubdomain().ConvertFromProvider("MAYÚSCULAS")!).Value);

            var convert = EntityFrameworkConverter.ToValueObject<Email, string>();
            Assert.AreEqual("no es un correo", ((Email)convert.ConvertFromProvider("no es un correo")!).Value);
            Assert.AreEqual("ana@kitpymes.com", convert.ConvertToProvider(Email.Create("ana@kitpymes.com")));
        }
    }
}