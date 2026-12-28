using AutoMapper;
using Fin.Application.DTOs;
using Fin.Application.http.RequestDTO;
using Fin.Application.Interfaces;
using Fin.Application.Interfaces.Repositories;
using Fin.Application.Notificacoes;
using Fin.Application.Services;
using Fin.Domain.Enums;
using Fin.Domain.Exceptions;
using Fin.Domain.Models;
using Moq;

namespace Application.UnitTests
{
    public class TransacaoServiceTest
    {
        private const string UserId = "user-123";
        private const string CategoriaId = "cat-123";

        private readonly Mock<ITransacaoRepository> _transacaoRepository = new();
        private readonly Mock<ICategoriaRepository> _categoriaRepository = new();
        private readonly Mock<IUnitOfWork> _unitOfWork = new();
        private readonly Mock<INotificador> _notificador = new();
        private readonly Mock<IMapper> _mapper = new();
        private readonly TransactionService _service;

        private readonly List<Transacao> _adicionadas = new();
        private readonly List<Transacao> _adicionadasEmLote = new();

        public TransacaoServiceTest()
        {
            _service = new TransactionService(
                _transacaoRepository.Object,
                _categoriaRepository.Object,
                _unitOfWork.Object,
                _notificador.Object,
                _mapper.Object);

            _unitOfWork
                .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<TransacaoDTO>>>(), It.IsAny<CancellationToken>()))
                .Returns((Func<Task<TransacaoDTO>> op, CancellationToken _) => op());
            _unitOfWork
                .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<bool>>>(), It.IsAny<CancellationToken>()))
                .Returns((Func<Task<bool>> op, CancellationToken _) => op());

            _mapper.Setup(m => m.Map<TransacaoDTO>(It.IsAny<Transacao>()))
                .Returns((Transacao s) => s == null ? null! : ToDto(s));
            _mapper.Setup(m => m.Map<IEnumerable<TransacaoDTO>>(It.IsAny<IEnumerable<Transacao>>()))
                .Returns((IEnumerable<Transacao> s) => s?.Select(ToDto).ToList()!);

            _notificador.Setup(n => n.Handle<IEnumerable<TransacaoDTO>>(It.IsAny<string>()))
                .Returns((IEnumerable<TransacaoDTO>)null!);
            _notificador.Setup(n => n.Handle<IEnumerable<SaldoMensalDTO>>(It.IsAny<string>()))
                .Returns((IEnumerable<SaldoMensalDTO>)null!);

            _categoriaRepository
                .Setup(r => r.GetByIdAsync(CategoriaId, UserId))
                .ReturnsAsync(Categoria(CategoriaId, TransacaoType.Despesa));
            _categoriaRepository
                .Setup(r => r.IsCategoryHiddenAsync(UserId, It.IsAny<string>()))
                .ReturnsAsync(false);

            _transacaoRepository.Setup(r => r.AddAsync(It.IsAny<Transacao>()))
                .ReturnsAsync(true)
                .Callback<Transacao>(t => _adicionadas.Add(t));
            _transacaoRepository.Setup(r => r.AddRangeAsync(It.IsAny<List<Transacao>>()))
                .ReturnsAsync(true)
                .Callback<List<Transacao>>(l => _adicionadasEmLote.AddRange(l));
            _transacaoRepository.Setup(r => r.UpdateAsync(It.IsAny<Transacao>())).ReturnsAsync(true);
            _transacaoRepository.Setup(r => r.DeleteAsync(It.IsAny<Transacao>())).ReturnsAsync(true);
            _transacaoRepository.Setup(r => r.RemoveRangeAsync(It.IsAny<List<Transacao>>())).ReturnsAsync(true);
            _transacaoRepository.Setup(r => r.GetByParentTransactionId(It.IsAny<string>()))
                .ReturnsAsync(new List<Transacao>());
        }

        #region Helpers

        private static TransacaoDTO ToDto(Transacao s) => new()
        {
            Id = s.Id,
            UserId = s.UserId,
            Type = s.Type,
            Titulo = s.Titulo,
            Valor = s.Valor,
            CategoriaId = s.CategoriaId,
            DataMovimentacao = s.DataMovimentacao,
            IsRecurring = s.IsRecurring,
            RecorrenciaType = s.RecorrenciaType,
            RecorrenciaEndDate = s.RecorrenciaEndDate,
            Parcelas = s.Parcelas,
            ParcelaAtual = s.ParcelaAtual,
            ParentTransactionId = s.ParentTransactionId
        };

        private static Categoria Categoria(string id, TransacaoType type, string? userId = null, bool isDefault = true)
            => new() { Id = id, Name = "Cat", Type = type, UserId = userId!, IsDefault = isDefault };

        private static TransactionRequest Request(
            TransacaoType type = TransacaoType.Despesa,
            decimal amount = 100m,
            bool recorrente = false,
            int? parcelas = null,
            string categoria = CategoriaId,
            string descricao = "Notebook",
            DateTime? data = null)
            => new()
            {
                Type = type,
                Description = descricao,
                Amount = amount,
                CategoryId = categoria,
                TransactionDate = data ?? new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified),
                IsRecurring = recorrente,
                Parcelas = parcelas
            };

        private static Transacao Existente(
            string id = "t-1",
            TransacaoType type = TransacaoType.Despesa,
            decimal valor = 100m,
            string titulo = "Compra",
            bool recorrente = false,
            int? parcelas = null,
            string? parentId = null,
            string categoriaId = CategoriaId)
            => new()
            {
                Id = id,
                UserId = UserId,
                Type = type,
                Titulo = titulo,
                Valor = valor,
                CategoriaId = categoriaId,
                IsRecurring = recorrente,
                Parcelas = parcelas,
                ParcelaAtual = parcelas.HasValue ? 1 : null,
                ParentTransactionId = parentId,
                DataMovimentacao = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                UpdatedAt = DateTime.UtcNow.AddDays(-10)
            };

        private static TransacaoDTO Dto(
            decimal valor = 100m,
            string titulo = "Compra",
            bool recorrente = false,
            int? parcelas = null,
            string categoriaId = CategoriaId,
            DateTime? data = null)
            => new()
            {
                Titulo = titulo,
                Valor = valor,
                IsRecurring = recorrente,
                Parcelas = parcelas,
                CategoriaId = categoriaId,
                DataMovimentacao = data ?? new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Unspecified)
            };

        private void ExistenteNoRepositorio(Transacao t)
            => _transacaoRepository.Setup(r => r.GetByIdAsync(t.Id, UserId, It.IsAny<bool>())).ReturnsAsync(t);

        private void VerificaErro(string mensagem)
            => _notificador.Verify(n => n.Handle<It.IsAnyType>(mensagem), Times.AtLeastOnce);

        #endregion

        #region Domínio: rateio e títulos

        [Theory]
        [InlineData(100.00, 3)]
        [InlineData(10.00, 6)]
        [InlineData(0.05, 3)]
        [InlineData(999.99, 7)]
        [InlineData(100.00, 120)]
        public void CalcularValoresParcelas_SomaSempreIgualAoTotal(double total, int parcelas)
        {
            var valorTotal = (decimal)total;
            var valores = Transacao.CalcularValoresParcelas(valorTotal, parcelas);

            Assert.Equal(parcelas, valores.Count);
            Assert.Equal(valorTotal, valores.Sum());
            Assert.All(valores, v => Assert.Equal(v, decimal.Round(v, 2)));
        }

        [Fact]
        public void CalcularValoresParcelas_CemEmTres_PrimeiraAbsorveCentavo()
        {
            var valores = Transacao.CalcularValoresParcelas(100m, 3);

            Assert.Equal(new[] { 33.34m, 33.33m, 33.33m }, valores);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(121)]
        public void CalcularValoresParcelas_ForaDoLimite_Lanca(int parcelas)
            => Assert.Throws<ArgumentOutOfRangeException>(() => Transacao.CalcularValoresParcelas(100m, parcelas));

        [Fact]
        public void FormatarTituloParcela_NaoDuplicaSufixo()
        {
            Assert.Equal("Notebook (1/4)", Transacao.FormatarTituloParcela("Notebook (1/3)", 1, 4));
            Assert.Equal("Notebook", Transacao.ExtrairTituloBaseParcela("Notebook (2/3)"));
        }

        [Fact]
        public void FormatarTituloParcela_NuncaUltrapassa255()
        {
            var titulo = Transacao.FormatarTituloParcela(new string('a', 255), 10, 12);

            Assert.True(titulo.Length <= Transacao.MaxTituloLength);
            Assert.EndsWith(" (10/12)", titulo);
        }

        #endregion

        #region Criação

        [Fact]
        public async Task Create_DespesaParcelada_RateiaCentavosSemPerda()
        {
            var result = await _service.CreateTransactionAsync(Request(recorrente: true, parcelas: 3), UserId);

            Assert.NotNull(result);
            var todas = _adicionadas.Concat(_adicionadasEmLote).OrderBy(t => t.ParcelaAtual).ToList();
            Assert.Equal(3, todas.Count);
            Assert.Equal(new[] { 33.34m, 33.33m, 33.33m }, todas.Select(t => t.Valor));
            Assert.Equal(100m, todas.Sum(t => t.Valor));
            Assert.Equal(new[] { "Notebook (1/3)", "Notebook (2/3)", "Notebook (3/3)" }, todas.Select(t => t.Titulo));
            Assert.All(_adicionadasEmLote, f => Assert.Equal(_adicionadas[0].Id, f.ParentTransactionId));
            _unitOfWork.Verify(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<TransacaoDTO>>>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Create_DespesaParcelada_TituloJaComSufixoNaoDuplica()
        {
            await _service.CreateTransactionAsync(
                Request(recorrente: true, parcelas: 4, descricao: "Notebook (1/3)"), UserId);

            Assert.Equal("Notebook (1/4)", _adicionadas[0].Titulo);
        }

        [Fact]
        public async Task Create_RendaRecorrente_Gera12LancamentosNaJanelaUnificada()
        {
            _categoriaRepository.Setup(r => r.GetByIdAsync(CategoriaId, UserId))
                .ReturnsAsync(Categoria(CategoriaId, TransacaoType.Renda));

            await _service.CreateTransactionAsync(Request(TransacaoType.Renda, recorrente: true), UserId);

            var mae = _adicionadas.Single();
            Assert.Equal(mae.DataMovimentacao.AddMonths(11), mae.RecorrenciaEndDate);
            Assert.Equal(11, _adicionadasEmLote.Count);
            Assert.All(_adicionadasEmLote, f =>
            {
                Assert.True(f.IsRecurring);
                Assert.Equal(mae.Id, f.ParentTransactionId);
            });
            Assert.Equal(mae.DataMovimentacao.AddMonths(11), _adicionadasEmLote.Max(f => f.DataMovimentacao));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(121)]
        [InlineData(null)]
        public async Task Create_ParcelasInvalidas_RejeitaSemPersistir(int? parcelas)
        {
            var result = await _service.CreateTransactionAsync(Request(recorrente: true, parcelas: parcelas), UserId);

            Assert.Null(result);
            _transacaoRepository.Verify(r => r.AddAsync(It.IsAny<Transacao>()), Times.Never);
            _unitOfWork.Verify(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<TransacaoDTO>>>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-10)]
        public async Task Create_ValorNaoPositivo_Rejeita(double valor)
        {
            var result = await _service.CreateTransactionAsync(Request(amount: (decimal)valor), UserId);

            Assert.Null(result);
            _transacaoRepository.Verify(r => r.AddAsync(It.IsAny<Transacao>()), Times.Never);
        }

        [Fact]
        public async Task Create_TituloCurtoDemais_Rejeita()
        {
            var result = await _service.CreateTransactionAsync(Request(descricao: " a "), UserId);

            Assert.Null(result);
            _transacaoRepository.Verify(r => r.AddAsync(It.IsAny<Transacao>()), Times.Never);
        }

        [Fact]
        public async Task Create_CategoriaInexistente_Rejeita()
        {
            _categoriaRepository.Setup(r => r.GetByIdAsync("x", UserId)).ReturnsAsync((Categoria)null!);

            var result = await _service.CreateTransactionAsync(Request(categoria: "x"), UserId);

            Assert.Null(result);
            VerificaErro("Categoria não encontrada!");
            _transacaoRepository.Verify(r => r.AddAsync(It.IsAny<Transacao>()), Times.Never);
        }

        [Fact]
        public async Task Create_CategoriaDeOutroUsuario_Rejeita()
        {
            _categoriaRepository.Setup(r => r.GetByIdAsync("outra", UserId))
                .ReturnsAsync(Categoria("outra", TransacaoType.Despesa, "other-user", isDefault: false));

            var result = await _service.CreateTransactionAsync(Request(categoria: "outra"), UserId);

            Assert.Null(result);
            VerificaErro("Você não tem permissão para utilizar esta categoria.");
        }

        [Fact]
        public async Task Create_CategoriaDeTipoIncompativel_Rejeita()
        {
            _categoriaRepository.Setup(r => r.GetByIdAsync("renda", UserId))
                .ReturnsAsync(Categoria("renda", TransacaoType.Renda));

            var result = await _service.CreateTransactionAsync(Request(categoria: "renda"), UserId);

            Assert.Null(result);
            VerificaErro("O tipo da categoria não é compatível com o tipo da transação.");
        }

        [Fact]
        public async Task Create_CategoriaOculta_Rejeita()
        {
            _categoriaRepository.Setup(r => r.IsCategoryHiddenAsync(UserId, CategoriaId)).ReturnsAsync(true);

            var result = await _service.CreateTransactionAsync(Request(), UserId);

            Assert.Null(result);
            _transacaoRepository.Verify(r => r.AddAsync(It.IsAny<Transacao>()), Times.Never);
        }

        [Fact]
        public async Task Create_DataUnspecified_PersisteComoUtcMeiaNoite()
        {
            await _service.CreateTransactionAsync(
                Request(data: new DateTime(2026, 3, 10, 15, 30, 0, DateTimeKind.Unspecified)), UserId);

            var salva = _adicionadas.Single();
            Assert.Equal(DateTimeKind.Utc, salva.DataMovimentacao.Kind);
            Assert.Equal(new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc), salva.DataMovimentacao);
        }

        [Fact]
        public async Task Create_FalhaAoSalvarLote_NotificaErroParaRollback()
        {
            _transacaoRepository.Setup(r => r.AddRangeAsync(It.IsAny<List<Transacao>>())).ReturnsAsync(false);

            var result = await _service.CreateTransactionAsync(Request(recorrente: true, parcelas: 3), UserId);

            Assert.Null(result);
            VerificaErro("Houve um erro ao salvar as parcelas/recorrências!");
        }

        [Fact]
        public async Task Create_TransacaoUnica_LimpaMetadadosDeParcela()
        {
            await _service.CreateTransactionAsync(Request(parcelas: 5), UserId);

            var salva = _adicionadas.Single();
            Assert.Null(salva.Parcelas);
            Assert.Null(salva.ParcelaAtual);
            Assert.Empty(_adicionadasEmLote);
        }

        #endregion

        #region Atualização: principal

        [Fact]
        public async Task Update_ParceladaParaUnica_ValorInalterado_RestauraTotalExato()
        {
            var mae = Existente(valor: 33.34m, titulo: "Notebook (1/3)", recorrente: true, parcelas: 3);
            var filhas = new List<Transacao>
            {
                Existente("f2", valor: 33.33m, titulo: "Notebook (2/3)", parcelas: 3, parentId: mae.Id),
                Existente("f3", valor: 33.33m, titulo: "Notebook (3/3)", parcelas: 3, parentId: mae.Id)
            };
            ExistenteNoRepositorio(mae);
            _transacaoRepository.Setup(r => r.GetByParentTransactionId(mae.Id)).ReturnsAsync(filhas);

            var result = await _service.UpdateTransactionAsync(
                mae.Id, Dto(valor: 33.34m, titulo: "Notebook (1/3)", recorrente: false), UserId);

            Assert.NotNull(result);
            Assert.Equal(100m, mae.Valor);
            Assert.Equal("Notebook", mae.Titulo);
            Assert.False(mae.IsRecurring);
            Assert.Null(mae.Parcelas);
            Assert.Null(mae.ParcelaAtual);
            _transacaoRepository.Verify(r => r.RemoveRangeAsync(filhas), Times.Once);
            _transacaoRepository.Verify(r => r.AddRangeAsync(It.IsAny<List<Transacao>>()), Times.Never);
        }

        [Fact]
        public async Task Update_ParceladaParaUnica_ValorEditado_UsaValorDiretoSemMultiplicar()
        {
            var mae = Existente(valor: 33.34m, titulo: "Notebook (1/3)", recorrente: true, parcelas: 3);
            ExistenteNoRepositorio(mae);
            _transacaoRepository.Setup(r => r.GetByParentTransactionId(mae.Id))
                .ReturnsAsync(new List<Transacao> { Existente("f2", valor: 33.33m, parentId: mae.Id) });

            await _service.UpdateTransactionAsync(
                mae.Id, Dto(valor: 150m, titulo: "Notebook (1/3)", recorrente: false), UserId);

            Assert.Equal(150m, mae.Valor);
        }

        [Fact]
        public async Task Update_ParceladaMudaDe3Para4_ValorInalterado_ReratearTotalSemDuplicarSufixo()
        {
            var mae = Existente(valor: 33.34m, titulo: "Notebook (1/3)", recorrente: true, parcelas: 3);
            ExistenteNoRepositorio(mae);
            _transacaoRepository.Setup(r => r.GetByParentTransactionId(mae.Id)).ReturnsAsync(new List<Transacao>
            {
                Existente("f2", valor: 33.33m, parentId: mae.Id),
                Existente("f3", valor: 33.33m, parentId: mae.Id)
            });

            await _service.UpdateTransactionAsync(
                mae.Id, Dto(valor: 33.34m, titulo: "Notebook (1/3)", recorrente: true, parcelas: 4), UserId);

            Assert.Equal(25m, mae.Valor);
            Assert.Equal("Notebook (1/4)", mae.Titulo);
            Assert.Equal(4, mae.Parcelas);
            Assert.Equal(3, _adicionadasEmLote.Count);
            Assert.Equal(100m, mae.Valor + _adicionadasEmLote.Sum(f => f.Valor));
            Assert.Equal(new[] { "Notebook (2/4)", "Notebook (3/4)", "Notebook (4/4)" },
                _adicionadasEmLote.Select(f => f.Titulo));
        }

        [Fact]
        public async Task Update_UnicaParaRendaRecorrente_Gera12LancamentosEAtualizaUpdatedAt()
        {
            var unica = Existente(type: TransacaoType.Renda, titulo: "Salario");
            ExistenteNoRepositorio(unica);
            _categoriaRepository.Setup(r => r.GetByIdAsync(CategoriaId, UserId))
                .ReturnsAsync(Categoria(CategoriaId, TransacaoType.Renda));
            var antes = unica.UpdatedAt;

            await _service.UpdateTransactionAsync(unica.Id, Dto(titulo: "Salario", recorrente: true), UserId);

            Assert.True(unica.IsRecurring);
            Assert.Equal(unica.DataMovimentacao.AddMonths(11), unica.RecorrenciaEndDate);
            Assert.Equal(11, _adicionadasEmLote.Count);
            Assert.True(unica.UpdatedAt > antes);
        }

        [Fact]
        public async Task Update_Data_PersisteComoUtc()
        {
            var unica = Existente();
            ExistenteNoRepositorio(unica);

            await _service.UpdateTransactionAsync(
                unica.Id, Dto(data: new DateTime(2026, 5, 20, 10, 0, 0, DateTimeKind.Unspecified)), UserId);

            Assert.Equal(new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), unica.DataMovimentacao);
            Assert.Equal(DateTimeKind.Utc, unica.DataMovimentacao.Kind);
        }

        [Fact]
        public async Task Update_TrocaParaCategoriaOculta_Rejeita()
        {
            var unica = Existente();
            ExistenteNoRepositorio(unica);
            _categoriaRepository.Setup(r => r.GetByIdAsync("oculta", UserId))
                .ReturnsAsync(Categoria("oculta", TransacaoType.Despesa));
            _categoriaRepository.Setup(r => r.IsCategoryHiddenAsync(UserId, "oculta")).ReturnsAsync(true);

            var result = await _service.UpdateTransactionAsync(unica.Id, Dto(categoriaId: "oculta"), UserId);

            Assert.Null(result);
            _transacaoRepository.Verify(r => r.UpdateAsync(It.IsAny<Transacao>()), Times.Never);
        }

        [Fact]
        public async Task Update_MantemMesmaCategoriaOculta_Permite()
        {
            var unica = Existente();
            ExistenteNoRepositorio(unica);
            _categoriaRepository.Setup(r => r.IsCategoryHiddenAsync(UserId, CategoriaId)).ReturnsAsync(true);

            var result = await _service.UpdateTransactionAsync(unica.Id, Dto(titulo: "Novo titulo"), UserId);

            Assert.NotNull(result);
            Assert.Equal("Novo titulo", unica.Titulo);
        }

        [Fact]
        public async Task Update_NaoEncontrada_Notifica()
        {
            _transacaoRepository.Setup(r => r.GetByIdAsync("x", UserId)).ReturnsAsync((Transacao)null!);

            var result = await _service.UpdateTransactionAsync("x", Dto(), UserId);

            Assert.Null(result);
            VerificaErro("Transação não encontrada!");
        }

        #endregion

        #region Atualização: filhas

        [Fact]
        public async Task Update_FilhaDeDespesa_EdicaoIndividualNaoGeraNetas()
        {
            var filha = Existente("f2", valor: 33.33m, titulo: "Notebook (2/3)", parcelas: 3, parentId: "mae");
            ExistenteNoRepositorio(filha);
            var antes = filha.UpdatedAt;

            var result = await _service.UpdateTransactionAsync(
                filha.Id, Dto(valor: 40m, titulo: "Notebook (2/3) ajustado", recorrente: false), UserId);

            Assert.NotNull(result);
            Assert.Equal(40m, filha.Valor);
            Assert.Equal("mae", filha.ParentTransactionId);
            Assert.True(filha.UpdatedAt > antes);
            _transacaoRepository.Verify(r => r.AddRangeAsync(It.IsAny<List<Transacao>>()), Times.Never);
            _transacaoRepository.Verify(r => r.RemoveRangeAsync(It.IsAny<List<Transacao>>()), Times.Never);
        }

        [Fact]
        public async Task Update_FilhaDeDespesa_TentaParcelar_Rejeita()
        {
            var filha = Existente("f2", titulo: "Notebook (2/3)", parcelas: 3, parentId: "mae");
            ExistenteNoRepositorio(filha);

            var result = await _service.UpdateTransactionAsync(
                filha.Id, Dto(recorrente: true, parcelas: 4), UserId);

            Assert.Null(result);
            VerificaErro("Não é permitido alterar o parcelamento a partir de uma parcela filha. Edite a primeira parcela.");
            _transacaoRepository.Verify(r => r.UpdateAsync(It.IsAny<Transacao>()), Times.Never);
            _transacaoRepository.Verify(r => r.AddRangeAsync(It.IsAny<List<Transacao>>()), Times.Never);
        }

        [Fact]
        public async Task Update_FilhaDeRenda_TentaDesfazerRecorrencia_Rejeita()
        {
            var filha = Existente("f2", type: TransacaoType.Renda, recorrente: true, parentId: "mae");
            ExistenteNoRepositorio(filha);

            var result = await _service.UpdateTransactionAsync(filha.Id, Dto(recorrente: false), UserId);

            Assert.Null(result);
            VerificaErro("Não é permitido alterar a recorrência a partir de um lançamento filho. Edite a transação principal.");
        }

        [Fact]
        public async Task Update_FilhaDeRendaRecorrente_EdicaoIndividual_NaoGeraNetas()
        {
            var filha = Existente("f2", type: TransacaoType.Renda, recorrente: true, parentId: "mae");
            ExistenteNoRepositorio(filha);
            _categoriaRepository.Setup(r => r.GetByIdAsync(CategoriaId, UserId))
                .ReturnsAsync(Categoria(CategoriaId, TransacaoType.Renda));

            var result = await _service.UpdateTransactionAsync(
                filha.Id, Dto(valor: 7m, recorrente: true), UserId);

            Assert.NotNull(result);
            Assert.Equal(7m, filha.Valor);
            _transacaoRepository.Verify(r => r.AddRangeAsync(It.IsAny<List<Transacao>>()), Times.Never);
        }

        #endregion

        #region Exclusão

        [Fact]
        public async Task Delete_Mae_RemoveFilhasEMaeNoMesmoEscopoTransacional()
        {
            var mae = Existente(recorrente: true, parcelas: 3);
            var filhas = new List<Transacao> { Existente("f2", parentId: mae.Id), Existente("f3", parentId: mae.Id) };
            ExistenteNoRepositorio(mae);
            _transacaoRepository.Setup(r => r.GetByParentTransactionId(mae.Id)).ReturnsAsync(filhas);

            var ok = await _service.DeleteTransactionAsync(mae.Id, UserId);

            Assert.True(ok);
            _transacaoRepository.Verify(r => r.RemoveRangeAsync(filhas), Times.Once);
            _transacaoRepository.Verify(r => r.DeleteAsync(mae), Times.Once);
            _unitOfWork.Verify(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<bool>>>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Delete_ParcelaFilhaDeDespesa_Bloqueia()
        {
            var filha = Existente("f2", parcelas: 3, parentId: "mae");
            ExistenteNoRepositorio(filha);

            var ok = await _service.DeleteTransactionAsync(filha.Id, UserId);

            Assert.False(ok);
            _transacaoRepository.Verify(r => r.DeleteAsync(It.IsAny<Transacao>()), Times.Never);
        }

        [Fact]
        public async Task Delete_FilhaDeRendaRecorrente_RemoveSomenteAOcorrencia()
        {
            var filha = Existente("f2", type: TransacaoType.Renda, recorrente: true, parentId: "mae");
            ExistenteNoRepositorio(filha);

            var ok = await _service.DeleteTransactionAsync(filha.Id, UserId);

            Assert.True(ok);
            _transacaoRepository.Verify(r => r.DeleteAsync(filha), Times.Once);
            _transacaoRepository.Verify(r => r.RemoveRangeAsync(It.IsAny<List<Transacao>>()), Times.Never);
        }

        [Fact]
        public async Task Delete_OutroUsuario_Notifica()
        {
            var t = Existente();
            t.UserId = "other";
            ExistenteNoRepositorio(t);

            var ok = await _service.DeleteTransactionAsync(t.Id, UserId);

            Assert.False(ok);
            _transacaoRepository.Verify(r => r.DeleteAsync(It.IsAny<Transacao>()), Times.Never);
        }

        #endregion

        #region Consultas e datas UTC (#13)

        [Fact]
        public async Task ListByPeriod_UsaLimitesUtcIndependentesDoFusoLocal()
        {
            DateTime? inicio = null, fim = null;
            _transacaoRepository.Setup(r => r.GetByPeriodAsync(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<string?>()))
                .Callback<string, DateTime, DateTime, string?>((_, s, e, _) => { inicio = s; fim = e; })
                .ReturnsAsync(new List<Transacao>());

            await _service.ListTransactionsByPeriodAsync(
                UserId,
                new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified),
                new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));

            Assert.Equal(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), inicio);
            Assert.Equal(DateTimeKind.Utc, inicio!.Value.Kind);
            Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(-1), fim);
            Assert.Equal(DateTimeKind.Utc, fim!.Value.Kind);
        }

        [Fact]
        public async Task GetValuesByMonth_UsaLimitesUtc()
        {
            DateTime? inicio = null, fim = null;
            _transacaoRepository.Setup(r => r.GetValuesByMonth(UserId, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .Callback<string, DateTime, DateTime>((_, s, e) => { inicio = s; fim = e; })
                .ReturnsAsync(new List<SaldoMensalDTO>());

            await _service.GetValuesByMonth(
                UserId,
                new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified),
                new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified));

            Assert.Equal(DateTimeKind.Utc, inicio!.Value.Kind);
            Assert.Equal(DateTimeKind.Utc, fim!.Value.Kind);
            Assert.Equal(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), inicio);
        }

        [Fact]
        public async Task GetSaldoTotal_UsaInicioDoProximoMesEmUtc()
        {
            DateTime? limite = null;
            _transacaoRepository.Setup(r => r.GetSaldoTotal(UserId, It.IsAny<DateTime>()))
                .Callback<string, DateTime>((_, d) => limite = d)
                .ReturnsAsync(10m);

            var saldo = await _service.GetSaldoTotalAsync(UserId);

            Assert.Equal(10m, saldo);
            Assert.Equal(DateTimeKind.Utc, limite!.Value.Kind);
            Assert.Equal(1, limite.Value.Day);
        }

        [Fact]
        public async Task ListByPeriod_DatasNulas_Notifica()
        {
            var result = await _service.ListTransactionsByPeriodAsync(UserId, null, DateTime.UtcNow);

            Assert.Null(result);
            _notificador.Verify(n => n.Handle<IEnumerable<TransacaoDTO>>("As datas iniciais e finais são obrigatórias!"), Times.Once);
        }

        [Fact]
        public async Task ListByPeriod_InicioMaiorQueFim_Notifica()
        {
            var result = await _service.ListTransactionsByPeriodAsync(UserId, DateTime.UtcNow.AddDays(1), DateTime.UtcNow);

            Assert.Null(result);
            _notificador.Verify(n => n.Handle<IEnumerable<TransacaoDTO>>("A data de fim deve ser maior que a data de início!"), Times.Once);
        }

        [Fact]
        public async Task GetTransaction_DeOutroUsuario_Notifica()
        {
            var t = Existente();
            t.UserId = "other";
            ExistenteNoRepositorio(t);

            var result = await _service.GetTransactionAsync(t.Id, UserId);

            Assert.Null(result);
            VerificaErro("Você não tem permissão para ver essa Transação!");
        }

        [Fact]
        public async Task GetTransaction_ErroDeBanco_NotificaERetornaNull()
        {
            _transacaoRepository.Setup(r => r.GetByIdAsync("x", UserId, true))
                .ThrowsAsync(new DatabaseException("falha"));

            var result = await _service.GetTransactionAsync("x", UserId);

            Assert.Null(result);
            VerificaErro("Erro no banco: falha");
        }

        [Fact]
        public async Task GetTransaction_UsaAsNoTrackingTrue()
        {
            var t = Existente();
            _transacaoRepository.Setup(r => r.GetByIdAsync(t.Id, UserId, true)).ReturnsAsync(t);

            var result = await _service.GetTransactionAsync(t.Id, UserId);

            Assert.NotNull(result);
            _transacaoRepository.Verify(r => r.GetByIdAsync(t.Id, UserId, true), Times.Once);
        }

        [Fact]
        public async Task ListTransactions_Paginado_RetornaMetadadosEItens()
        {
            var items = new List<Transacao> { Existente("t1"), Existente("t2") };
            _transacaoRepository.Setup(r => r.GetPagedAsync(UserId, 2, 50))
                .ReturnsAsync((items, 105));

            var result = await _service.ListTransactionsAsync(UserId, page: 2, pageSize: 50);

            Assert.NotNull(result);
            Assert.Equal(2, result.Page);
            Assert.Equal(50, result.PageSize);
            Assert.Equal(105, result.TotalCount);
            Assert.Equal(3, result.TotalPages);
            Assert.Equal(2, result.Items.Count());
        }

        [Theory]
        [InlineData(0, 500, 1, 200)]
        [InlineData(-3, 0, 1, 1)]
        [InlineData(3, 25, 3, 25)]
        public async Task ListTransactions_NormalizaParametrosForaDosLimites(
            int inputPage, int inputPageSize, int expectedPage, int expectedPageSize)
        {
            _transacaoRepository.Setup(r => r.GetPagedAsync(UserId, expectedPage, expectedPageSize))
                .ReturnsAsync((Enumerable.Empty<Transacao>(), 0));

            var result = await _service.ListTransactionsAsync(UserId, inputPage, inputPageSize);

            Assert.NotNull(result);
            Assert.Equal(expectedPage, result.Page);
            Assert.Equal(expectedPageSize, result.PageSize);
            Assert.Equal(0, result.TotalPages);
            _transacaoRepository.Verify(r => r.GetPagedAsync(UserId, expectedPage, expectedPageSize), Times.Once);
        }

        [Fact]
        public async Task ListTransactions_ErroDeBanco_NotificaERetornaNull()
        {
            var temNotificacao = false;
            _notificador.Setup(n => n.Handle<(IEnumerable<Transacao>, int)>(It.IsAny<string>()))
                .Callback(() => temNotificacao = true)
                .Returns(((IEnumerable<Transacao>)null!, 0));
            _notificador.Setup(n => n.TemNotificacao()).Returns(() => temNotificacao);

            _transacaoRepository.Setup(r => r.GetPagedAsync(UserId, 1, 50))
                .ThrowsAsync(new DatabaseException("db down"));

            var result = await _service.ListTransactionsAsync(UserId);

            Assert.Null(result);
            VerificaErro("Erro no banco: db down");
        }

        #endregion
    }
}
