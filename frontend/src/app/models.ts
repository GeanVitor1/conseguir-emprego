export type ModeloTrabalho = 'NaoInformado' | 'Remoto' | 'Hibrido' | 'Presencial';
export type NivelVaga = 'NaoInformado' | 'Estagio' | 'Junior' | 'Pleno' | 'Senior' | 'Especialista';
export type NivelIA = 'NaoMenciona' | 'Menciona' | 'Libera';
export type StatusVaga = 'Nova' | 'Interessado' | 'Candidatado' | 'Entrevista' | 'Descartada';

export interface VagaResumo {
  id: number;
  titulo: string;
  empresa: string;
  fonte: string;
  url: string;
  local: string | null;
  modelo: ModeloTrabalho;
  nivel: NivelVaga;
  nivelIA: NivelIA;
  emIngles: boolean;
  termosIA: string[];
  tecnologias: string[];
  pontuacao: number;
  publicadaEm: string | null;
  status: StatusVaga;
}

export interface VagaDetalhe extends VagaResumo {
  motivos: string[];
  prazoInscricao: string | null;
  statusAtualizadoEm: string | null;
  observacoes: string | null;
  descricao: string;
  mensagemSugerida: string;
}

export interface Resumo {
  total: number;
  liberamIA: number;
  remotas: number;
  porStatus: Record<StatusVaga, number>;
  idadeMaximaDias: number;
  ultimaColeta: string | null;
  coletaEmAndamento: boolean;
}

export interface ResultadoColeta {
  encontradas: number;
  novas: number;
  atualizadas: number;
  foraDaStack: number;
  erros: string[];
}

export interface Filtros {
  iaMinima: NivelIA | '';
  modelo: ModeloTrabalho | '';
  status: StatusVaga | '';
  busca: string;
  pontuacaoMinima: number;
  /** 0 = qualquer data */
  diasMaximos: number;
  idioma: '' | 'portugues' | 'ingles';
  ordenar: 'pontuacao' | 'data';
}

export const ROTULO_MODELO: Record<ModeloTrabalho, string> = {
  NaoInformado: 'Modelo não informado',
  Remoto: 'Remoto',
  Hibrido: 'Híbrido',
  Presencial: 'Presencial',
};

export const ROTULO_NIVEL: Record<NivelVaga, string> = {
  NaoInformado: 'Nível não informado',
  Estagio: 'Estágio',
  Junior: 'Júnior',
  Pleno: 'Pleno',
  Senior: 'Sênior',
  Especialista: 'Especialista',
};

export const ROTULO_STATUS: Record<StatusVaga, string> = {
  Nova: 'Nova',
  Interessado: 'Quero me candidatar',
  Candidatado: 'Candidatura enviada',
  Entrevista: 'Entrevista',
  Descartada: 'Descartada',
};

export const STATUS: StatusVaga[] = ['Nova', 'Interessado', 'Candidatado', 'Entrevista', 'Descartada'];
