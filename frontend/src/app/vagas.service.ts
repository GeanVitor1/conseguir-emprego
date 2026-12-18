import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Filtros, ResultadoColeta, Resumo, StatusVaga, VagaDetalhe, VagaResumo } from './models';

@Injectable({ providedIn: 'root' })
export class VagasService {
  private readonly http = inject(HttpClient);

  listar(filtros: Filtros) {
    let params = new HttpParams()
      .set('pontuacaoMinima', filtros.pontuacaoMinima)
      .set('ordenar', filtros.ordenar);
    if (filtros.diasMaximos > 0) params = params.set('diasMaximos', filtros.diasMaximos);
    if (filtros.idioma) params = params.set('idioma', filtros.idioma);
    if (filtros.iaMinima) params = params.set('iaMinima', filtros.iaMinima);
    if (filtros.modelo) params = params.set('modelo', filtros.modelo);
    if (filtros.status) params = params.set('status', filtros.status);
    if (filtros.busca.trim()) params = params.set('busca', filtros.busca.trim());
    return this.http.get<VagaResumo[]>('/api/vagas', { params });
  }

  obter(id: number) {
    return this.http.get<VagaDetalhe>(`/api/vagas/${id}`);
  }

  atualizar(id: number, dados: { status?: StatusVaga; observacoes?: string }) {
    return this.http.patch<VagaDetalhe>(`/api/vagas/${id}`, dados);
  }

  resumo() {
    return this.http.get<Resumo>('/api/vagas/resumo');
  }

  coletarAgora() {
    return this.http.post<ResultadoColeta>('/api/coleta', {});
  }
}
