import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';

async function openNewMonitorForm() {
  const user = userEvent.setup();
  render(<App />);
  await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
  await user.click(await screen.findByRole('link', { name: 'Monitores' }));
  await user.click(screen.getByRole('link', { name: /Nuevo monitor/i }));
  await user.type(screen.getByLabelText('Comando cURL'), 'curl https://www.example.dev/');
  await user.click(screen.getByRole('button', { name: 'Importar cURL' }));
  return user;
}

describe('Monitor form assertions', () => {
  it('adds an empty row and blocks saving until it is filled in', async () => {
    const user = await openNewMonitorForm();

    await user.click(screen.getByRole('button', { name: 'Aserción' }));
    const types = screen.getAllByLabelText('Tipo de aserción');
    expect(types[1]).toHaveValue('');

    await user.click(screen.getByRole('button', { name: 'Crear monitor' }));

    expect(screen.getByText('Elige un tipo de aserción.')).toBeInTheDocument();
    expect(types[1]).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByRole('heading', { name: 'Nuevo monitor' })).toBeInTheDocument();
  });

  it('resets the row to latency defaults when switching the type', async () => {
    const user = await openNewMonitorForm();

    await user.click(screen.getByRole('button', { name: 'Aserción' }));
    await user.selectOptions(screen.getAllByLabelText('Tipo de aserción')[1], 'maxLatencyMs');

    const operator = screen.getAllByLabelText('Operador')[1];
    expect(operator).toHaveValue('lessThanOrEqual');
    expect(within(operator).queryByRole('option', { name: 'Igual a' })).not.toBeInTheDocument();
    expect(screen.getAllByLabelText('Valor esperado')[1]).toHaveValue('1000');

    await user.click(screen.getByRole('button', { name: 'Crear monitor' }));
    expect(await screen.findByRole('heading', { name: /GET www\.example\.dev/ })).toBeInTheDocument();
  });

  it('shows a Spanish message next to an invalid JSONPath row', async () => {
    const user = await openNewMonitorForm();

    await user.click(screen.getByRole('button', { name: 'Aserción' }));
    await user.selectOptions(screen.getAllByLabelText('Tipo de aserción')[1], 'jsonPath');
    await user.type(screen.getByLabelText('Expresión JSONPath'), 'status');
    await user.type(screen.getAllByLabelText('Valor esperado')[1], 'ok');
    await user.click(screen.getByRole('button', { name: 'Crear monitor' }));

    expect(screen.getByText('La expresión JSONPath debe empezar por «$».')).toBeInTheDocument();
    expect(screen.getByLabelText('Expresión JSONPath')).toHaveAttribute('aria-invalid', 'true');

    await user.type(screen.getByLabelText('Expresión JSONPath'), '{Home}$.');
    expect(screen.queryByText('La expresión JSONPath debe empezar por «$».')).not.toBeInTheDocument();
  });
});

describe('Monitor form stored secrets', () => {
  it('warns when a new server would delete the stored headers', async () => {
    const user = userEvent.setup();
    render(<App />);
    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
    await user.click(await screen.findByRole('link', { name: 'Monitores' }));
    await user.click((await screen.findAllByRole('link', { name: /Auth & Token Health/ }))[0]);
    await user.click(await screen.findByRole('link', { name: /Editar/ }));

    const url = await screen.findByLabelText('URL');
    await waitFor(() => expect(url).not.toHaveValue(''));
    const notice = /este monitor llamará a otro servidor/;

    await user.type(url, '/otra');
    expect(screen.queryByText(notice)).not.toBeInTheDocument();

    await user.clear(url);
    await user.type(url, 'https://otro.example.com/');
    expect(screen.getByText(notice)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Cabecera' }));
    expect(screen.queryByText(notice)).not.toBeInTheDocument();
  });
});
