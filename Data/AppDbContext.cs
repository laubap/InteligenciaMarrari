using Microsoft.EntityFrameworkCore;
using IAApi.Services.AnomalyDetection.Runtime;
using IAApi.Services.AnomalyDetection.Multivariate;
using IAApi.Services.AnomalyDetection.Runtime.Persistence;

public class AppDbContext :
    DbContext,
    IRuntimeRolloutDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<TagIaConfig> TagsIaConfig { get; set; } = null!;
    public DbSet<TagPerfilIa> PerfisIa { get; set; } = null!;
    // Versões do perfil (BACKLOG 37, D3a; a predição não lê esta tabela).
    public DbSet<TagPerfilVersaoIa> PerfisVersoesIa { get; set; } = null!;
    public DbSet<TagContextoIa> TagsContextoIa { get; set; } = null!;
    public DbSet<TagDependenciaIa> TagDependenciasIa { get; set; } = null!;
    // Baseline condicionado por regime operacional.
public DbSet<TagRegimeOperacionalIa> TagsRegimesOperacionaisIa { get; set; } = null!;
    // Componentes 2..N do regime combinado (RC-5; só lidos com RegimeCombinado:Habilitado).
    public DbSet<TagRegimeComponenteIa> TagsRegimesComponentesIa { get; set; } = null!;
    // BACKLOG 43 (G0): cadastro genérico das regras por tag. Nada lê estas
    // tabelas na detecção até a parte 2 (atrás das chaves, desligadas).
    public DbSet<TagContadorVidaIa> TagsContadoresVidaIa { get; set; } = null!;
    public DbSet<TagEstadoEquipamentoIa> TagsEstadosEquipamentoIa { get; set; } = null!;
    public DbSet<TagFaixaValidaIa> TagsFaixasValidasIa { get; set; } = null!;
    public DbSet<TagValorCongeladoIa> TagsValoresCongeladosIa { get; set; } = null!;
    // BACKLOG 44: balanço de massa de um reservatório (tag de nível + vazões).
    public DbSet<TagBalancoMassaIa> TagsBalancosMassaIa { get; set; } = null!;
    // BACKLOG 45: relação entre tags (tag prevista + entradas) e as versões de cada alteração.
    public DbSet<TagRelacaoIa> TagsRelacoesIa { get; set; } = null!;
    public DbSet<TagRelacaoVersaoIa> TagsRelacoesVersoesIa { get; set; } = null!;
    public DbSet<AnomaliaDetectada> AnomaliasDetectadas { get; set; } = null!;
    public DbSet<AnomaliaDetalheTecnicoIa> AnomaliasDetalhesTecnicosIa { get; set; } = null!;
    // Comparação IA × CLP (seção comparacaoClp do arquivo técnico; só a tela IA × CLP lê).
    public DbSet<ComparacaoClpConfigIa> ComparacoesClpIa { get; set; } = null!;
    public DbSet<AnomaliaDependenciaDetectada> AnomaliaDependenciasDetectadas { get; set; } = null!;
    public DbSet<ProcessoIa> ProcessosIa { get; set; } = null!;
    public DbSet<ProcessoTagIa> ProcessoTagsIa { get; set; } = null!;
    public DbSet<EquipamentoIa> EquipamentosIa { get; set; } = null!;
    public DbSet<EquipamentoTagIa> EquipamentoTagsIa { get; set; } = null!;
    public DbSet<ProcessoEquipamentoIa> ProcessoEquipamentosIa { get; set; } = null!;
    public DbSet<FeedbackAnomaliaIa> FeedbackAnomaliasIa { get; set; }
    public DbSet<ConfiguracaoIA> ConfiguracoesIA { get; set; }
    public DbSet<MotivoAnomaliaIA> MotivosAnomaliaIA { get; set; }
    public DbSet<AcaoRecomendadaIA> AcoesRecomendadasIA { get; set; }
    public DbSet<CategoriaFalhaIA> CategoriasFalhaIA { get; set; }
    public DbSet<JanelaTreinamentoTagIa> JanelasTreinamentoTagsIa { get; set; }
    public DbSet<ModeloTagIaStatus> ModelosTagsIaStatus { get; set; }
    public DbSet<GrupoAnaliseIa> GruposAnaliseIa { get; set; } = null!;
    public DbSet<GrupoAnaliseTagIa> GrupoAnaliseTagsIa { get; set; } = null!;
    public DbSet<RuntimeRolloutSnapshot> RuntimeRolloutSnapshots { get; set; } = null!;
    public DbSet<MultivariateIndustrialEventReviewIa> MultivariateIndustrialEventReviews { get; set; } = null!;

    public DbSet<TagComportamentoIa> TagsComportamentosIa { get; set; } = null!;
    public DbSet<TagComportamentoSnapshotIa> TagsComportamentosSnapshotsIa { get; set; } = null!;
    public DbSet<TagComportamentoOcorrenciaIa> TagsComportamentosOcorrenciasIa { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TagIaConfig>()
            .HasIndex(x => new { x.ClienteId, x.TagName })
            .IsUnique();

        // BACKLOG 43 (A5): linhas existentes ficam com false (nada muda).
        modelBuilder.Entity<TagIaConfig>()
            .Property(x => x.SomenteEvidenciaIndependente)
            .HasDefaultValue(false);

            /*
 * Uma tag pode possuir no máximo uma configuração de regime
 * operacional por cliente.
 *
 * Caso futuramente existam múltiplos regimes possíveis para a
 * mesma tag, a configuração deverá ser remodelada explicitamente
 * em vez de permitir combinações ambíguas.
 */
modelBuilder.Entity<TagRegimeOperacionalIa>()
    .HasIndex(x => new
    {
        x.ClienteId,
        x.TagName
    })
    .IsUnique();

        // Regime combinado (PLANO_REGIME_COMBINADO.md §6.2, opção (a)):
        // componentes 2..N de uma configuração de regime; o componente 1
        // é a TagRegime da própria configuração. Um componente por posição.
        modelBuilder.Entity<TagRegimeComponenteIa>(entity =>
        {
            entity.ToTable("TagsRegimesComponentesIa", table =>
                table.HasCheckConstraint(
                    "CK_TagsRegimesComponentesIa_Ordem",
                    "\"Ordem\" >= 2"));

            entity.HasOne<TagRegimeOperacionalIa>()
                .WithMany()
                .HasForeignKey(x => x.ConfiguracaoId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => new { x.ConfiguracaoId, x.Ordem })
                .IsUnique();
        });

        // BACKLOG 43 (G0): regras por tag. Uma linha por cliente + tag em cada
        // tabela; os CHECKs repetem só os invariantes que o código também valida.
        modelBuilder.Entity<TagContadorVidaIa>(entity =>
        {
            entity.ToTable("TagsContadoresVidaIa", table =>
                table.HasCheckConstraint(
                    "CK_TagsContadoresVidaIa_Avanco",
                    "\"AvancoEsperadoPorMinuto\" > 0"));

            entity.HasIndex(x => new { x.ClienteId, x.TagName })
                .IsUnique();
        });

        modelBuilder.Entity<TagEstadoEquipamentoIa>(entity =>
        {
            entity.ToTable("TagsEstadosEquipamentoIa", table =>
                table.HasCheckConstraint(
                    "CK_TagsEstadosEquipamentoIa_Estados",
                    "length(\"EstadosAnomalos\") > 0"));

            // Restrict: apagar um equipamento com regra cadastrada falha, em
            // vez de apagar a regra junto sem aviso.
            entity.HasOne(x => x.EquipamentoIa)
                .WithMany()
                .HasForeignKey(x => x.EquipamentoIaId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.ClienteId, x.TagName })
                .IsUnique();
        });

        modelBuilder.Entity<TagFaixaValidaIa>(entity =>
        {
            entity.ToTable("TagsFaixasValidasIa", table =>
                table.HasCheckConstraint(
                    "CK_TagsFaixasValidasIa_Faixa",
                    "\"Maximo\" > \"Minimo\""));

            entity.HasIndex(x => new { x.ClienteId, x.TagName })
                .IsUnique();
        });

        modelBuilder.Entity<TagValorCongeladoIa>(entity =>
        {
            entity.ToTable("TagsValoresCongeladosIa");

            entity.HasIndex(x => new { x.ClienteId, x.TagName })
                .IsUnique();
        });

        // BACKLOG 44: mesmo padrão das regras da T43.
        modelBuilder.Entity<TagBalancoMassaIa>(entity =>
        {
            entity.ToTable("TagsBalancosMassaIa", table =>
            {
                table.HasCheckConstraint(
                    "CK_TagsBalancosMassaIa_Coeficiente",
                    "\"Coeficiente\" > 0");
                table.HasCheckConstraint(
                    "CK_TagsBalancosMassaIa_Tolerancia",
                    "\"ToleranciaDeficit\" > 0");
                table.HasCheckConstraint(
                    "CK_TagsBalancosMassaIa_Fluxos",
                    "length(\"Fluxos\") > 0");
            });

            // Restrict, como no estado do equipamento.
            entity.HasOne(x => x.EquipamentoIa)
                .WithMany()
                .HasForeignKey(x => x.EquipamentoIaId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.ClienteId, x.TagName })
                .IsUnique();
        });

        // BACKLOG 45: padrão das regras da T43/T44, mas único por cliente +
        // tag + nome (uma linha por condição de estado da mesma tag prevista).
        modelBuilder.Entity<TagRelacaoIa>(entity =>
        {
            entity.ToTable("TagsRelacoesIa", table =>
            {
                table.HasCheckConstraint(
                    "CK_TagsRelacoesIa_Tolerancia",
                    "\"ToleranciaDesvio\" > 0");
                table.HasCheckConstraint(
                    "CK_TagsRelacoesIa_Sigma",
                    "\"Sigma1Minuto\" > 0");
                table.HasCheckConstraint(
                    "CK_TagsRelacoesIa_Multiplicador",
                    "\"Multiplicador\" > 0");
                table.HasCheckConstraint(
                    "CK_TagsRelacoesIa_Entradas",
                    "length(\"Entradas\") > 0");
                table.HasCheckConstraint(
                    "CK_TagsRelacoesIa_Nome",
                    "length(\"Nome\") > 0");
            });

            // Restrict, como no estado do equipamento e no balanço.
            entity.HasOne(x => x.EquipamentoIa)
                .WithMany()
                .HasForeignKey(x => x.EquipamentoIaId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.ClienteId, x.TagName, x.Nome })
                .IsUnique();
        });

        // BACKLOG 45: versões no padrão da PerfisVersoesIa (sem FK; a
        // "versão anterior" é a de maior Id da relação).
        modelBuilder.Entity<TagRelacaoVersaoIa>(entity =>
        {
            entity.ToTable("TagsRelacoesVersoesIa");

            entity.HasIndex(x => new { x.ClienteId, x.RelacaoIaId });
        });

        modelBuilder.Entity<TagPerfilIa>()
            .HasIndex(x => new { x.ClienteId, x.TagName })
            .IsUnique();

        // BACKLOG 37, D3a: sem FK para PerfisIa (o reset do DevController
        // apaga os perfis) e sem CHECK em Origem (validada no código).
        modelBuilder.Entity<TagPerfilVersaoIa>(entity =>
        {
            entity.ToTable("PerfisVersoesIa");

            entity.HasIndex(x => new { x.ClienteId, x.TagName, x.DataVersao });
        });

        modelBuilder.Entity<TagContextoIa>()
            .HasIndex(x => new { x.ClienteId, x.TagName })
            .IsUnique();

        modelBuilder.Entity<TagDependenciaIa>()
            .HasIndex(x => new { x.ClienteId, x.TagName, x.TagDependente })
            .IsUnique();

        // Detalhe técnico da leitura anômala: no máximo um por anomalia.
        modelBuilder.Entity<AnomaliaDetalheTecnicoIa>(entity =>
        {
            entity.ToTable("AnomaliasDetalhesTecnicosIa");
            entity.HasOne<AnomaliaDetectada>()
                .WithMany()
                .HasForeignKey(x => x.AnomaliaDetectadaId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.AnomaliaDetectadaId).IsUnique();
        });

        // Comparação IA × CLP (importação técnica): uma linha por cliente. A detecção não lê.
        modelBuilder.Entity<ComparacaoClpConfigIa>(entity =>
        {
            entity.ToTable("ComparacoesClpIa");
            entity.HasIndex(x => x.ClienteId).IsUnique();
        });

        modelBuilder.Entity<AnomaliaDependenciaDetectada>()
            .HasOne(x => x.AnomaliaDetectada)
            .WithMany(x => x.Dependencias)
            .HasForeignKey(x => x.AnomaliaDetectadaId);

        modelBuilder.Entity<ProcessoIa>()
            .HasIndex(x => new { x.ClienteId, x.Nome })
            .IsUnique();

        modelBuilder.Entity<ProcessoTagIa>()
            .HasOne(x => x.ProcessoIa)
            .WithMany(x => x.Tags)
            .HasForeignKey(x => x.ProcessoIaId);

        // SQLite: índice único parcial garante no máximo um processo principal
        // para cada ClienteId + TagName, sem impedir vínculos secundários.
        modelBuilder.Entity<ProcessoTagIa>()
            .HasIndex(x => new { x.ClienteId, x.TagName })
            .IsUnique()
            .HasFilter("\"Principal\" = 1");

        modelBuilder.Entity<EquipamentoIa>()
            .HasIndex(x => new { x.ClienteId, x.Nome })
            .IsUnique();

        modelBuilder.Entity<EquipamentoTagIa>()
            .HasOne(x => x.EquipamentoIa)
            .WithMany(x => x.Tags)
            .HasForeignKey(x => x.EquipamentoIaId);

        modelBuilder.Entity<ProcessoEquipamentoIa>()
            .HasOne(x => x.Processo)
            .WithMany(x => x.Equipamentos)
            .HasForeignKey(x => x.ProcessoIaId);

        modelBuilder.Entity<ProcessoEquipamentoIa>()
            .HasOne(x => x.Equipamento)
            .WithMany(x => x.Processos)
            .HasForeignKey(x => x.EquipamentoIaId);

        modelBuilder.Entity<ProcessoEquipamentoIa>()
            .HasIndex(x => new
            {
                x.ProcessoIaId,
                x.EquipamentoIaId
            })
            .IsUnique();

        modelBuilder.Entity<ModeloTagIaStatus>()
            .HasIndex(x => new
            {
                x.ClienteId,
                x.TagName,
                x.TipoModelo
            })
            .IsUnique();

        modelBuilder.Entity<JanelaTreinamentoTagIa>()
            .HasIndex(x => new
            {
                x.ClienteId,
                x.TagName,
                x.DataHoraInicio,
                x.DataHoraFim
            });

        modelBuilder.Entity<GrupoAnaliseIa>()
            .HasIndex(x => new
            {
                x.ClienteId,
                x.Nome
            })
            .IsUnique();

        modelBuilder.Entity<GrupoAnaliseTagIa>()
            .HasOne(x => x.Grupo)
            .WithMany(x => x.Tags)
            .HasForeignKey(x => x.GrupoAnaliseIaId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<GrupoAnaliseTagIa>()
            .HasIndex(x => new
            {
                x.GrupoAnaliseIaId,
                x.TagName
            })
            .IsUnique();

        modelBuilder.Entity<RuntimeRolloutSnapshot>()
            .HasIndex(x => x.GeneratedAtUtc);

        // B3.24.2 / MV08.4D1 — revisão industrial persistida.
        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .ToTable("MultivariateIndustrialEventReviews");

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .Property(x => x.ClienteId)
            .HasMaxLength(128)
            .IsRequired();

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .Property(x => x.GroupName)
            .HasMaxLength(256)
            .IsRequired();

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .Property(x => x.SourceWindow)
            .HasMaxLength(32)
            .IsRequired();

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .Property(x => x.ReviewStatus)
            .HasMaxLength(64)
            .IsRequired();

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .Property(x => x.Reviewer)
            .HasMaxLength(256)
            .IsRequired();

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .Property(x => x.EvidenceReference)
            .HasMaxLength(512);

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .HasIndex(x => new
            {
                x.ClienteId,
                x.GroupName,
                x.MinuteIndex,
                x.SourceWindow,
                x.ModelVersion,
                x.ModelTrainedAtUtc,
                x.Threshold
            })
            .IsUnique();

        modelBuilder.Entity<MultivariateIndustrialEventReviewIa>()
            .HasIndex(x => new
            {
                x.ClienteId,
                x.GroupName,
                x.ReviewedAtUtc
            });

        // B3.25 — memória comportamental persistente.
        modelBuilder.Entity<TagComportamentoIa>()
            .HasIndex(x => new { x.ClienteId, x.TagName, x.Codigo })
            .IsUnique();

        modelBuilder.Entity<TagComportamentoIa>()
            .HasIndex(x => new { x.ClienteId, x.TagName, x.Status });

        modelBuilder.Entity<TagComportamentoSnapshotIa>()
            .HasIndex(x => new { x.TagComportamentoIaId, x.Versao })
            .IsUnique();

        modelBuilder.Entity<TagComportamentoSnapshotIa>()
            .HasOne<TagComportamentoIa>()
            .WithMany()
            .HasForeignKey(x => x.TagComportamentoIaId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TagComportamentoSnapshotIa>()
            .HasIndex(x => new { x.TagComportamentoIaId, x.DataCriacao });

        modelBuilder.Entity<TagComportamentoOcorrenciaIa>()
            .HasOne<TagComportamentoIa>()
            .WithMany()
            .HasForeignKey(x => x.TagComportamentoIaId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TagComportamentoOcorrenciaIa>()
            .HasIndex(x => new
            {
                x.TagComportamentoIaId,
                x.DataHoraInicio,
                x.DataHoraFim
            })
            .IsUnique();

        modelBuilder.Entity<TagComportamentoOcorrenciaIa>()
            .HasIndex(x => new { x.TagComportamentoIaId, x.DataHoraInicio });
    }
}