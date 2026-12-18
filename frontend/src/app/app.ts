import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  Filtros,
  ROTULO_MODELO,
  ROTULO_NIVEL,
  ROTULO_STATUS,
  Resumo,
  STATUS,
  StatusVaga,
  VagaDetalhe,
  VagaResumo,
} from './models';
import { VagasService } from './vagas.service';

@Component({
  selector: 'app-root',
  imports: [FormsModule],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  private readonly api = inject(VagasService);

  protected readonly rotuloModelo = ROTULO_MODELO;
  protected readonly rotuloNivel = ROTULO_NIVEL;
  protected readonly rotuloStatus = ROTULO_STATUS;
  protected readonly status = STATUS;

  // Começa mostrando o que você pediu: vagas remotas que liberam IA.
  protected filtros: Filtros = {
    iaMinima: 'Libera',
    modelo: 'Remoto',
    status: '',
    busca: '',
    pontuacaoMinima: 0,
    diasMaximos: 15,
    idioma: '',
    ordenar: 'pontuacao',
  };

  protected readonly vagas = signal<VagaResumo[]>([]);
  protected readonly resumo = signal<Resumo | null>(null);
  protected readonly selecionada = signal<VagaDetalhe | null>(null);
  protected readonly carregando = signal(false);
  protected readonly buscandoNovas = signal(false);
  protected readonly aviso = signal<string | null>(null);
  protected readonly copiado = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly idSelecionado = computed(() => this.selecionada()?.id ?? null);

  private temporizadorBusca?: ReturnType<typeof setTimeout>;

  ngOnInit() {
    this.carregar();
  }

  protected carregar() {
    this.carregando.set(true);
    this.erro.set(null);
    this.api.listar(this.filtros).subscribe({
      next: (vagas) => {
        this.vagas.set(vagas);
        this.carregando.set(false);
      },
      error: () => {
        this.erro.set('Não consegui falar com a API. Ela está rodando? (dotnet run na pasta backend)');
        this.carregando.set(false);
      },
    });
    this.api.resumo().subscribe((r) => this.resumo.set(r));
  }

  protected aoDigitar() {
    clearTimeout(this.temporizadorBusca);
    this.temporizadorBusca = setTimeout(() => this.carregar(), 350);
  }

  protected buscarNovas() {
    this.buscandoNovas.set(true);
    this.aviso.set(null);
    this.api.coletarAgora().subscribe({
      next: (r) => {
        this.buscandoNovas.set(false);
        const erros = r.erros.length ? ` Falhas: ${r.erros.join('; ')}` : '';
        this.aviso.set(`${r.novas} vagas novas, ${r.atualizadas} atualizadas.${erros}`);
        this.carregar();
      },
      error: (e) => {
        this.buscandoNovas.set(false);
        this.aviso.set(e.status === 409 ? 'Já tem uma busca rodando, espere um pouco.' : 'A busca falhou.');
      },
    });
  }

  protected abrir(vaga: VagaResumo) {
    this.copiado.set(false);
    this.api.obter(vaga.id).subscribe((d) => this.selecionada.set(d));
  }

  protected fechar() {
    this.selecionada.set(null);
  }

  protected mudarStatus(status: StatusVaga) {
    const atual = this.selecionada();
    if (!atual) return;
    this.api.atualizar(atual.id, { status }).subscribe((d) => {
      this.selecionada.set(d);
      this.vagas.update((lista) => lista.map((v) => (v.id === d.id ? { ...v, status: d.status } : v)));
      this.api.resumo().subscribe((r) => this.resumo.set(r));
    });
  }

  protected salvarObservacoes(texto: string) {
    const atual = this.selecionada();
    if (!atual || texto === (atual.observacoes ?? '')) return;
    this.api.atualizar(atual.id, { observacoes: texto }).subscribe((d) => this.selecionada.set(d));
  }

  protected async copiarMensagem() {
    const texto = this.selecionada()?.mensagemSugerida;
    if (!texto) return;
    await navigator.clipboard.writeText(texto);
    this.copiado.set(true);
    setTimeout(() => this.copiado.set(false), 2000);
  }

  protected classeNota(nota: number) {
    return nota >= 70 ? 'alta' : nota >= 45 ? 'media' : 'baixa';
  }

  protected tempoAtras(data: string | null) {
    if (!data) return '';
    const dias = Math.floor((Date.now() - new Date(data).getTime()) / 86_400_000);
    if (dias <= 0) return 'hoje';
    if (dias === 1) return 'ontem';
    if (dias < 30) return `há ${dias} dias`;
    const meses = Math.floor(dias / 30);
    return meses === 1 ? 'há 1 mês' : `há ${meses} meses`;
  }

  protected dataHora(data: string | null) {
    return data ? new Date(data).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' }) : '';
  }
}
