using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Kitpymes.Core.EntityFramework.Tests
{
    /// <summary>
    /// Después de guardar con una transacción abierta con OpenTransaction, la unidad de trabajo la confirma, la libera
    /// y deja Transaction a null. Antes la dejaba abierta en la propiedad: el siguiente Save, sin OpenTransaction,
    /// volvía a llamar a Commit sobre una transacción ya confirmada (con un proveedor relacional, InvalidOperationException
    /// después de haber guardado).
    /// La BD en memoria no tiene transacciones de verdad: aquí se prueba el estado de la unidad de trabajo, no la
    /// base de datos (un segundo Commit en memoria no lanza; el fallo relacional no se reproduce aquí).
    /// </summary>
    [TestClass]
    public class EntityFrameworkUnitOfWorkTransactionTests
    {
        [TestMethod]
        public void Save_ConTransaccionAbierta_LaCierraAlConfirmar()
        {
            using var context = CrearContexto();
            var unitOfWork = new FakeUnitOfWork(context);

            unitOfWork.OpenTransaction();
            context.Set<FakeEntity>().Add(NuevaEntidad(1));
            unitOfWork.Save(useChangeTracker: false);

            Assert.IsNull(unitOfWork.Transaction, "Save deja la transacción ya confirmada en Transaction.");
            Assert.AreEqual(1, context.Set<FakeEntity>().Count(), "Save no ha guardado la entidad.");
        }

        [TestMethod]
        public async Task SaveAsync_ConTransaccionAbierta_LaCierraAlConfirmar()
        {
            await using var context = CrearContexto();
            var unitOfWork = new FakeUnitOfWork(context);

            await unitOfWork.OpenTransactionAsync().ConfigureAwait(false);
            context.Set<FakeEntity>().Add(NuevaEntidad(1));
            await unitOfWork.SaveAsync(useChangeTracker: false).ConfigureAwait(false);

            Assert.IsNull(unitOfWork.Transaction, "SaveAsync deja la transacción ya confirmada en Transaction.");
            Assert.AreEqual(1, await context.Set<FakeEntity>().CountAsync().ConfigureAwait(false), "SaveAsync no ha guardado la entidad.");
        }

        [TestMethod]
        public async Task Save_DosVecesTrasUnaTransaccion_GuardaLasDos()
        {
            await using var context = CrearContexto();
            var unitOfWork = new FakeUnitOfWork(context);

            await unitOfWork.OpenTransactionAsync().ConfigureAwait(false);
            context.Set<FakeEntity>().Add(NuevaEntidad(1));
            await unitOfWork.SaveAsync(useChangeTracker: false).ConfigureAwait(false);

            context.Set<FakeEntity>().Add(NuevaEntidad(2));
            unitOfWork.Save(useChangeTracker: false);

            Assert.IsNull(unitOfWork.Transaction, "Tras el segundo Save queda una transacción en Transaction.");
            Assert.AreEqual(2, await context.Set<FakeEntity>().CountAsync().ConfigureAwait(false), "No se han guardado las dos entidades.");
        }

        // Guarda: pasa también con el código anterior; comprueba que sin OpenTransaction no aparece ninguna.
        [TestMethod]
        public void Save_SinTransaccion_NoAbreNinguna()
        {
            using var context = CrearContexto();
            var unitOfWork = new FakeUnitOfWork(context);

            context.Set<FakeEntity>().Add(NuevaEntidad(1));
            unitOfWork.Save(useChangeTracker: false);

            Assert.IsNull(unitOfWork.Transaction, "Save sin OpenTransaction deja una transacción en Transaction.");
            Assert.AreEqual(1, context.Set<FakeEntity>().Count(), "Save no ha guardado la entidad.");
        }

        private static FakeEntity NuevaEntidad(int id) => new FakeEntity(id, "Uno", "Apellido", new FakeValueObject());

        private static FakeContext CrearContexto()
            => new FakeContext(new DbContextOptionsBuilder<FakeContext>()
                .UseInMemoryDatabase($"bd-{Guid.NewGuid()}")
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options);

        private sealed class FakeUnitOfWork : EntityFrameworkUnitOfWork<FakeContext>
        {
            public FakeUnitOfWork(FakeContext context)
                : base(context)
            {
            }
        }
    }
}
